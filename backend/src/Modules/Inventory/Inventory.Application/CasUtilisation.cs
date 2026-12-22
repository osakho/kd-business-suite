using KdBusiness.Contracts.Catalog;
using KdBusiness.Contracts.Configuration;
using KdBusiness.Contracts.Inventory;
using KdBusiness.Contracts.Organization;
using KdBusiness.Contracts.Procurement;
using KdBusiness.Inventory.Domain;
using KdBusiness.SharedKernel;

namespace KdBusiness.Inventory.Application;

/// <summary>Levée par la persistance quand une autre transaction a modifié le même solde entre la lecture et l'écriture.</summary>
public sealed class ConflitConcurrenceException : Exception
{
    public ConflitConcurrenceException() : base("Conflit de concurrence sur un solde de stock.") { }

    public ConflitConcurrenceException(string message) : base(message) { }

    public ConflitConcurrenceException(string message, Exception inner) : base(message, inner) { }
}

/// <summary>Port de persistance du module Stock (implémenté dans Inventory.Persistence).</summary>
public interface IDepotStock
{
    /// <summary>Solde suivi (pour mise à jour), ou null s'il n'existe pas encore.</summary>
    Task<SoldeStock?> TrouverSoldeAsync(Guid societeId, Guid articleId, Guid siteId, CancellationToken ct);
    Task<MouvementStock?> TrouverMouvementAsync(Guid societeId, Guid mouvementId, CancellationToken ct);
    Task<bool> EstContrepasseAsync(Guid mouvementId, CancellationToken ct);

    /// <summary>Vrai si un document source (ex. une réception) a déjà produit ses mouvements : rend les gestionnaires idempotents.</summary>
    Task<bool> DocumentDejaMouvementeAsync(Guid societeId, string documentType, string documentReference, CancellationToken ct);
    Task<IReadOnlyList<MouvementStock>> MouvementsDuDocumentAsync(Guid societeId, string documentType, string documentReference, CancellationToken ct);
    Task<IReadOnlyList<SoldeDto>> ListerSoldesAsync(Guid societeId, Guid? siteId, Guid? articleId, CancellationToken ct);
    Task<IReadOnlyList<MouvementDto>> ListerMouvementsAsync(Guid societeId, Guid articleId, Guid? siteId, int max, CancellationToken ct);
    Task<IReadOnlyList<EcartProjection>> VerifierProjectionAsync(Guid societeId, CancellationToken ct);
    void Ajouter(SoldeStock solde);
    void Ajouter(MouvementStock mouvement);
    void Publier(MouvementStockEnregistreIntegration evenement);

    /// <summary>Enregistre tout dans une transaction. Lève <see cref="ConflitConcurrenceException"/> en cas de course perdue.</summary>
    Task EnregistrerAsync(CancellationToken ct);

    /// <summary>Oublie les changements en cours (avant une nouvelle tentative).</summary>
    void Reinitialiser();
}

public sealed record SoldeDto(Guid ArticleId, Guid SiteId, decimal Quantite, decimal CoutMoyenPondere, DateTime? DernierMouvementUtc);

public sealed record MouvementDto(
    Guid Id,
    Guid ArticleId,
    Guid SiteId,
    string Type,
    decimal Quantite,
    decimal CoutUnitaire,
    decimal SoldeApres,
    string? DocumentType,
    string? DocumentReference,
    string Motif,
    Guid ActeurId,
    DateTime DateUtc,
    Guid? MouvementLieId,
    string CorrelationId)
{
    public static MouvementDto De(MouvementStock m) => new(m.Id, m.ArticleId, m.SiteId, m.Type.ToString(), m.Quantite, m.CoutUnitaire, m.SoldeApres,
        m.DocumentType, m.DocumentReference, m.Motif, m.ActeurId, m.DateUtc, m.MouvementLieId, m.CorrelationId);
}

/// <param name="Quantite">Quantité saisie dans <paramref name="Unite"/> (unité de base si absente), convertie selon RM-105.</param>
public sealed record EnregistrerMouvementCommande(
    Guid SocieteId,
    Guid ArticleId,
    Guid SiteId,
    TypeMouvement Type,
    decimal Quantite,
    string? Unite,
    decimal? CoutUnitaire,
    string? DocumentType,
    string? DocumentReference);

public sealed record TransfererCommande(Guid SocieteId, Guid ArticleId, Guid SiteOrigineId, Guid SiteDestinationId, decimal Quantite, string? Unite, string? DocumentReference);

/// <summary>
/// Cas d'utilisation du stock (V-02, V-03). Le motif vient de l'en-tête X-Motif, l'acteur du jeton : rien de ce qui
/// sert à l'audit n'est pris dans le corps de la requête.
/// </summary>
public sealed class ServiceStock(
    IDepotStock depot,
    ILectureArticles articles,
    ILectureSites sites,
    ILectureParametres parametres,
    IContexteExecution contexte,
    IHorloge horloge)
{
    /// <summary>Nouvelles tentatives quand la course au même solde est perdue (vente simultanée du dernier article).</summary>
    public const int TentativesMax = 5;

    public async Task<Resultat<MouvementDto>> EnregistrerAsync(EnregistrerMouvementCommande c, CancellationToken ct)
    {
        Garde.Verifier(!string.Equals(c.DocumentType?.Trim(), DocumentReception, StringComparison.OrdinalIgnoreCase), "RM-201",
            "Les entrées de réception sont créées par le module Achats, pas par saisie manuelle.");
        Garde.Verifier(!string.Equals(c.DocumentType?.Trim(), DocumentVente, StringComparison.OrdinalIgnoreCase), "RM-101",
            "Les sorties de vente sont créées par la caisse, pas par saisie manuelle.");
        Garde.Verifier(TypesMouvement.SaisissableDirectement(c.Type), "RM-102", $"Un mouvement « {c.Type} » passe par son propre cas d'utilisation (transfert, contrepassation).");
        var controle = await ControlerAsync(c.SocieteId, c.ArticleId, c.SiteId, ct);
        if (controle.Erreur is not null)
        {
            return controle.Erreur;
        }

        var quantite = controle.Article!.VersUniteBase(c.Quantite, c.Unite);
        var demande = new DemandeMouvement(c.Type, quantite, Motif(), c.CoutUnitaire, c.DocumentType, c.DocumentReference);
        var mouvements = await ExecuterAsync(c.SocieteId, [(c.ArticleId, c.SiteId, _ => demande)], ct);
        return mouvements.EstSucces ? MouvementDto.De(mouvements.Valeur![0]) : mouvements.Erreur!;
    }

    /// <summary>Transfert = sortie du site d'origine + entrée liée sur le site de destination, dans une seule transaction (RM-102).</summary>
    public async Task<Resultat<IReadOnlyList<MouvementDto>>> TransfererAsync(TransfererCommande c, CancellationToken ct)
    {
        if (c.SiteOrigineId == c.SiteDestinationId)
        {
            return Erreur.Validation("Un transfert relie deux sites différents.");
        }

        var origine = await ControlerAsync(c.SocieteId, c.ArticleId, c.SiteOrigineId, ct);
        if (origine.Erreur is not null)
        {
            return origine.Erreur;
        }

        var destination = await ControlerAsync(c.SocieteId, c.ArticleId, c.SiteDestinationId, ct);
        if (destination.Erreur is not null)
        {
            return destination.Erreur;
        }

        var quantite = origine.Article!.VersUniteBase(c.Quantite, c.Unite);
        var motif = Motif();
        var resultat = await ExecuterAsync(c.SocieteId,
        [
            (c.ArticleId, c.SiteOrigineId, _ => new DemandeMouvement(TypeMouvement.TransfertSortie, quantite, motif, null, "Transfert", c.DocumentReference)),
            // L'entrée est valorisée au coût de la sortie : le transfert ne crée ni ne détruit de valeur.
            (c.ArticleId, c.SiteDestinationId, precedents => new DemandeMouvement(TypeMouvement.TransfertEntree, quantite, motif, precedents[0].CoutUnitaire,
                "Transfert", c.DocumentReference, precedents[0].Id)),
        ], ct);
        return resultat.EstSucces ? Resultat<IReadOnlyList<MouvementDto>>.Succes(resultat.Valeur!.Select(MouvementDto.De).ToList()) : resultat.Erreur!;
    }

    /// <summary>
    /// RM-002 : la seule correction possible est un mouvement inverse avec motif, une seule fois par mouvement, et par
    /// quelqu'un d'autre que l'auteur du mouvement d'origine (RM-007).
    /// </summary>
    public async Task<Resultat<MouvementDto>> ContrepasserAsync(Guid societeId, Guid mouvementId, CancellationToken ct)
    {
        var origine = await depot.TrouverMouvementAsync(societeId, mouvementId, ct);
        if (origine is null)
        {
            return Erreur.Introuvable("Mouvement");
        }

        Garde.Verifier(origine.Type != TypeMouvement.Contrepassation, "RM-002", "On ne contrepasse pas une contrepassation : saisir un nouveau mouvement.");
        Garde.Verifier(origine.Type is not (TypeMouvement.TransfertSortie or TypeMouvement.TransfertEntree), "RM-002", "Un transfert se corrige par un transfert inverse.");
        Garde.Verifier(origine.ActeurId != contexte.UtilisateurId, "RM-007", "L'auteur d'un mouvement ne peut pas le contrepasser lui-même.");
        if (await depot.EstContrepasseAsync(origine.Id, ct))
        {
            return Erreur.Conflit("Ce mouvement a déjà été contrepassé.");
        }

        var demande = new DemandeMouvement(TypeMouvement.Contrepassation, -origine.Quantite, Motif(), origine.CoutUnitaire, "Contrepassation", origine.Id.ToString(), origine.Id);
        var resultat = await ExecuterAsync(societeId, [(origine.ArticleId, origine.SiteId, _ => demande)], ct);
        return resultat.EstSucces ? MouvementDto.De(resultat.Valeur![0]) : resultat.Erreur!;
    }

    /// <summary>
    /// Entrées d'achat d'une réception (V-06), appelées par le gestionnaire d'événement de l'outbox. Idempotent : une
    /// réception déjà traitée est ignorée (l'outbox garantit « au moins une fois », pas « exactement une fois »).
    /// L'acteur du mouvement est le réceptionnaire (RM-103), pas le compte système qui exécute le traitement.
    /// </summary>
    public async Task EntrerReceptionAsync(ReceptionEnregistreeIntegration e, CancellationToken ct)
    {
        var reference = e.ReceptionId.ToString();
        if (await depot.DocumentDejaMouvementeAsync(e.SocieteId, DocumentReception, reference, ct))
        {
            return;
        }

        var motif = Motif();
        var etapes = e.Lignes.GroupBy(l => l.ArticleId)
            .Select(g => (g.Key, e.SiteId, (Func<IReadOnlyList<MouvementStock>, DemandeMouvement>)(_ => new DemandeMouvement(TypeMouvement.EntreeAchat,
                g.Sum(l => l.Quantite), motif, CoutPondere(g), DocumentReception, reference))))
            .ToList();
        var resultat = await ExecuterAsync(e.SocieteId, etapes, ct, e.RecuParId);
        if (!resultat.EstSucces)
        {
            throw new InvalidOperationException($"Réception {e.Numero} non entrée en stock : {resultat.Erreur!.Message}");
        }
    }

    public const string DocumentReception = "Reception";

    public const string DocumentVente = "Vente";
    public const string DocumentAnnulationVente = "AnnulationVente";

    /// <summary>
    /// Sortie d'une vente (V-09), appelée par le module Ventes. RM-106 s'applique comme pour toute sortie : la vente du
    /// dernier article par deux caisses n'en laisse passer qu'une. Idempotente : une vente déjà sortie renvoie ses
    /// mouvements sans en créer d'autres (reprise après erreur réseau, nouvelle tentative de la vente).
    /// </summary>
    public async Task<IReadOnlyList<SortieVente>> SortirVenteAsync(Guid societeId, Guid siteId, string reference, IReadOnlyList<LigneSortieVente> lignes,
        Guid vendeurId, string motif, CancellationToken ct)
    {
        var existants = await depot.MouvementsDuDocumentAsync(societeId, DocumentVente, reference, ct);
        if (existants.Count > 0)
        {
            return existants.Select(m => new SortieVente(m.ArticleId, m.Id, -m.Quantite, m.CoutUnitaire)).ToList();
        }

        var site = await sites.TrouverAsync(societeId, siteId, ct);
        Garde.Verifier(site is { Actif: true }, "RM-106", "Site de vente introuvable ou inactif.");
        var etapes = lignes.GroupBy(l => l.ArticleId)
            .Select(g => (g.Key, siteId, (Func<IReadOnlyList<MouvementStock>, DemandeMouvement>)(_ => new DemandeMouvement(TypeMouvement.SortieVente,
                g.Sum(l => l.QuantiteBase), motif, null, DocumentVente, reference))))
            .ToList();
        var resultat = await ExecuterAsync(societeId, etapes, ct, vendeurId);
        if (!resultat.EstSucces)
        {
            throw new RegleMetierException("RM-106", resultat.Erreur!.Message);
        }

        return resultat.Valeur!.Select(m => new SortieVente(m.ArticleId, m.Id, -m.Quantite, m.CoutUnitaire)).ToList();
    }

    /// <summary>
    /// Compensation d'une sortie de vente qui n'a pas pu être enregistrée côté Ventes : contrepassation de chaque
    /// mouvement, par l'acteur système (ce n'est pas une correction humaine, RM-007 ne s'applique pas), une seule fois.
    /// </summary>
    public async Task AnnulerSortieVenteAsync(Guid societeId, string reference, string motif, CancellationToken ct)
    {
        foreach (var m in await depot.MouvementsDuDocumentAsync(societeId, DocumentVente, reference, ct))
        {
            if (await depot.EstContrepasseAsync(m.Id, ct))
            {
                continue;
            }

            var demande = new DemandeMouvement(TypeMouvement.Contrepassation, -m.Quantite, motif, m.CoutUnitaire, DocumentAnnulationVente, reference, m.Id);
            var resultat = await ExecuterAsync(societeId, [(m.ArticleId, m.SiteId, _ => demande)], ct, ContexteSysteme.IdentifiantSysteme);
            if (!resultat.EstSucces)
            {
                throw new InvalidOperationException($"Compensation de la vente {reference} impossible : {resultat.Erreur!.Message}");
            }
        }
    }

    public async Task<IReadOnlyList<Guid>> ArticlesInsuffisantsAsync(Guid societeId, Guid siteId, IReadOnlyList<LigneSortieVente> lignes, CancellationToken ct)
    {
        if (string.Equals(await parametres.ValeurAsync(societeId, ClesParametres.StockNegatifAutorise, ct), "true", StringComparison.OrdinalIgnoreCase))
        {
            return [];
        }

        var manquants = new List<Guid>();
        foreach (var g in lignes.GroupBy(l => l.ArticleId))
        {
            var solde = await depot.TrouverSoldeAsync(societeId, g.Key, siteId, ct);
            if ((solde?.Quantite ?? 0m) < g.Sum(l => l.QuantiteBase))
            {
                manquants.Add(g.Key);
            }
        }

        return manquants;
    }

    private static decimal CoutPondere(IEnumerable<LigneReceptionIntegration> lignes)
    {
        var liste = lignes.ToList();
        var quantite = liste.Sum(l => l.Quantite);
        return decimal.Round(liste.Sum(l => l.Quantite * l.CoutUnitaire) / quantite, 4, MidpointRounding.AwayFromZero);
    }

    public async Task<Resultat<IReadOnlyList<SoldeDto>>> ListerSoldesAsync(Guid societeId, Guid? siteId, Guid? articleId, CancellationToken ct)
        => SocieteVisible(societeId) ? Resultat<IReadOnlyList<SoldeDto>>.Succes(await depot.ListerSoldesAsync(societeId, siteId, articleId, ct)) : Erreur.Introuvable("Société");

    public async Task<Resultat<IReadOnlyList<MouvementDto>>> ListerMouvementsAsync(Guid societeId, Guid articleId, Guid? siteId, CancellationToken ct)
        => SocieteVisible(societeId) ? Resultat<IReadOnlyList<MouvementDto>>.Succes(await depot.ListerMouvementsAsync(societeId, articleId, siteId, 500, ct)) : Erreur.Introuvable("Société");

    /// <summary>RM-101 : la projection doit égaler la somme des mouvements. Une liste non vide est une anomalie à investiguer.</summary>
    public async Task<Resultat<IReadOnlyList<EcartProjection>>> VerifierProjectionAsync(Guid societeId, CancellationToken ct)
        => SocieteVisible(societeId) ? Resultat<IReadOnlyList<EcartProjection>>.Succes(await depot.VerifierProjectionAsync(societeId, ct)) : Erreur.Introuvable("Société");

    /// <summary>
    /// Cœur de la concurrence (V-03) : lire le solde, appliquer la règle en domaine, écrire avec contrôle de version.
    /// Si une autre transaction a gagné la course, on relit et on réessaie : la seconde vente du dernier article voit
    /// alors un stock nul et est refusée par RM-106, au lieu de rendre le stock négatif.
    /// </summary>
    private async Task<Resultat<IReadOnlyList<MouvementStock>>> ExecuterAsync(
        Guid societeId, IReadOnlyList<(Guid ArticleId, Guid SiteId, Func<IReadOnlyList<MouvementStock>, DemandeMouvement> Demande)> etapes, CancellationToken ct,
        Guid? acteurDocument = null)
    {
        var acteur = acteurDocument ?? contexte.UtilisateurId ?? throw new RegleMetierException("RM-103", "Un mouvement de stock exige un acteur identifié.");
        var negatifAutorise = string.Equals(await parametres.ValeurAsync(societeId, ClesParametres.StockNegatifAutorise, ct), "true", StringComparison.OrdinalIgnoreCase);
        for (var tentative = 1; ; tentative++)
        {
            var maintenant = TronquerMs(horloge.MaintenantUtc.UtcDateTime);
            var mouvements = new List<MouvementStock>();
            foreach (var (articleId, siteId, fabrique) in etapes)
            {
                var solde = await depot.TrouverSoldeAsync(societeId, articleId, siteId, ct);
                if (solde is null)
                {
                    solde = SoldeStock.Ouvrir(societeId, articleId, siteId);
                    depot.Ajouter(solde);
                }

                var mouvement = solde.Mouvementer(fabrique(mouvements), acteur, maintenant, contexte.CorrelationId, negatifAutorise);
                depot.Ajouter(mouvement);
                depot.Publier(new MouvementStockEnregistreIntegration(mouvement.Id, societeId, articleId, siteId, mouvement.Type.ToString(),
                    mouvement.Quantite, mouvement.CoutUnitaire, mouvement.SoldeApres));
                mouvements.Add(mouvement);
            }

            try
            {
                await depot.EnregistrerAsync(ct);
                return mouvements;
            }
            catch (ConflitConcurrenceException) when (tentative < TentativesMax)
            {
                depot.Reinitialiser();
            }
            catch (ConflitConcurrenceException)
            {
                depot.Reinitialiser();
                return Erreur.Conflit("Stock très sollicité : opération non enregistrée, réessayer.");
            }
        }
    }

    private async Task<(ArticleResume? Article, Erreur? Erreur)> ControlerAsync(Guid societeId, Guid articleId, Guid siteId, CancellationToken ct)
    {
        if (!SocieteVisible(societeId))
        {
            return (null, Erreur.Introuvable("Société"));
        }

        var article = await articles.TrouverAsync(societeId, articleId, ct);
        if (article is null)
        {
            return (null, Erreur.Introuvable("Article"));
        }

        if (!article.Actif)
        {
            return (null, Erreur.Validation($"L'article {article.Sku} n'est pas actif : aucun nouveau mouvement."));
        }

        var site = await sites.TrouverAsync(societeId, siteId, ct);
        if (site is null)
        {
            return (null, Erreur.Introuvable("Site"));
        }

        return site.Actif ? (article, null) : (null, Erreur.Validation($"Le site « {site.Nom} » est inactif."));
    }

    private string Motif() => contexte.Motif ?? throw new RegleMetierException("RM-103", "Un motif est obligatoire pour tout mouvement de stock (en-tête X-Motif).");

    private bool SocieteVisible(Guid societeId) => contexte.SocietesAutorisees.Contains(societeId);

    private static DateTime TronquerMs(DateTime d) => new(d.Ticks - (d.Ticks % TimeSpan.TicksPerMillisecond), DateTimeKind.Utc);
}
