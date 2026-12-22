using System.Globalization;
using KdBusiness.Contracts.Catalog;
using KdBusiness.Contracts.Configuration;
using KdBusiness.Contracts.Organization;
using KdBusiness.Contracts.Procurement;
using KdBusiness.Procurement.Domain;
using KdBusiness.SharedKernel;

namespace KdBusiness.Procurement.Application;

/// <summary>Port de persistance du module Achats (implémenté dans Procurement.Persistence).</summary>
public interface IDepotAchats
{
    Task<bool> CodeFournisseurExisteAsync(Guid societeId, string code, CancellationToken ct);
    Task<Fournisseur?> TrouverFournisseurAsync(Guid societeId, Guid id, CancellationToken ct);
    Task<IReadOnlyList<Fournisseur>> ListerFournisseursAsync(Guid societeId, CancellationToken ct);
    Task<BonCommande?> TrouverBonCommandeAsync(Guid societeId, Guid id, CancellationToken ct);
    Task<IReadOnlyList<BonCommande>> ListerBonsCommandeAsync(Guid societeId, CancellationToken ct);
    Task<IReadOnlyList<Guid>> ReceptionnairesAsync(Guid bonCommandeId, CancellationToken ct);

    /// <summary>Quantités déjà facturées par ligne de commande (toutes factures confondues).</summary>
    Task<IReadOnlyDictionary<Guid, decimal>> QuantitesFactureesAsync(Guid bonCommandeId, CancellationToken ct);
    Task<bool> FactureExisteAsync(Guid fournisseurId, string numeroFournisseur, CancellationToken ct);
    Task<FactureFournisseur?> TrouverFactureAsync(Guid societeId, Guid id, CancellationToken ct);
    void Ajouter(Fournisseur fournisseur);
    void Ajouter(BonCommande bc);
    void Ajouter(Reception reception);
    void Ajouter(FactureFournisseur facture);
    void Publier(ReceptionEnregistreeIntegration evenement);
    Task EnregistrerAsync(CancellationToken ct);
}

public sealed record FournisseurDto(Guid Id, string Code, string RaisonSociale, string? Nif, string? Telephone, string? CoordonneesBancaires, string Statut, Guid CreeParId, Guid? ValideParId)
{
    /// <summary>Les coordonnées bancaires ne sortent jamais en clair (menace F4).</summary>
    public static FournisseurDto De(Fournisseur f) => new(f.Id, f.Code, f.RaisonSociale, f.Nif, f.Telephone, f.CoordonneesMasquees, f.Statut.ToString(), f.CreeParId, f.ValideParId);
}

public sealed record LigneBonCommandeDto(Guid Id, Guid ArticleId, string Designation, decimal Quantite, decimal PrixUnitaire, decimal QuantiteRecue);

public sealed record BonCommandeDto(Guid Id, string Numero, Guid FournisseurId, Guid SiteLivraisonId, string Devise, decimal Total, string Statut,
    Guid CreeParId, Guid? ValideParId, IReadOnlyList<LigneBonCommandeDto> Lignes)
{
    public static BonCommandeDto De(BonCommande b) => new(b.Id, b.Numero, b.FournisseurId, b.SiteLivraisonId, b.Devise, b.Total.Valeur, b.Statut.ToString(),
        b.CreeParId, b.ValideParId, b.Lignes.Select(l => new LigneBonCommandeDto(l.Id, l.ArticleId, l.Designation, l.Quantite, l.PrixUnitaire, l.QuantiteRecue)).ToList());
}

public sealed record ReceptionDto(Guid Id, string Numero, Guid BonCommandeId, Guid SiteId, Guid RecuParId, DateTime DateUtc, IReadOnlyList<LigneReceptionDto> Lignes);

public sealed record LigneReceptionDto(Guid LigneBonCommandeId, Guid ArticleId, decimal Quantite, decimal CoutUnitaire);

public sealed record FactureDto(Guid Id, string NumeroFournisseur, Guid FournisseurId, Guid BonCommandeId, DateOnly DateFacture, decimal Total, string Devise,
    string Statut, IReadOnlyList<string> Ecarts, Guid SaisieParId, Guid? AutoriseParId)
{
    public static FactureDto De(FactureFournisseur f) => new(f.Id, f.NumeroFournisseur, f.FournisseurId, f.BonCommandeId, f.DateFacture, f.Total.Valeur, f.Devise,
        f.Statut.ToString(), f.Ecarts?.Split('\n') ?? [], f.SaisieParId, f.AutoriseParId);
}

public sealed record CreerFournisseurCommande(Guid SocieteId, string Code, string RaisonSociale, string? Nif, string? Telephone, string? CoordonneesBancaires);

public sealed record CreerBonCommandeCommande(Guid SocieteId, Guid FournisseurId, Guid SiteLivraisonId, IReadOnlyList<LigneCommandeSaisie> Lignes);

/// <param name="Quantite">En unité de base de l'article.</param>
/// <param name="PrixUnitaire">HT, par unité de base, en devise de la société.</param>
public sealed record LigneCommandeSaisie(Guid ArticleId, decimal Quantite, decimal PrixUnitaire);

public sealed record SaisirFactureCommande(Guid SocieteId, Guid BonCommandeId, string NumeroFournisseur, DateOnly DateFacture, IReadOnlyList<LigneFactureSaisie> Lignes);

/// <summary>
/// Cas d'utilisation des achats (V-06, RM-201..204). L'acteur vient toujours du jeton : les contrôles de séparation
/// des tâches ne peuvent pas être trompés par le corps de la requête.
/// </summary>
public sealed class ServiceAchats(
    IDepotAchats depot,
    ILectureArticles articles,
    ILectureSites sites,
    ILectureSocietes societes,
    ILectureParametres parametres,
    INumeroteurDocuments numeroteur,
    IContexteExecution contexte,
    IHorloge horloge)
{
    public async Task<Resultat<IReadOnlyList<FournisseurDto>>> ListerFournisseursAsync(Guid societeId, CancellationToken ct)
        => Visible(societeId) ? Resultat<IReadOnlyList<FournisseurDto>>.Succes((await depot.ListerFournisseursAsync(societeId, ct)).Select(FournisseurDto.De).ToList()) : Erreur.Introuvable("Société");

    public async Task<Resultat<FournisseurDto>> CreerFournisseurAsync(CreerFournisseurCommande c, CancellationToken ct)
    {
        if (!Visible(c.SocieteId))
        {
            return Erreur.Introuvable("Société");
        }

        if (await depot.CodeFournisseurExisteAsync(c.SocieteId, c.Code.Trim().ToUpperInvariant(), ct))
        {
            return Erreur.Conflit($"Le code fournisseur « {c.Code} » existe déjà.");
        }

        var fournisseur = Fournisseur.Creer(c.SocieteId, c.Code, c.RaisonSociale, Acteur(), c.Nif, c.Telephone, c.CoordonneesBancaires);
        depot.Ajouter(fournisseur);
        await depot.EnregistrerAsync(ct);
        return FournisseurDto.De(fournisseur);
    }

    public async Task<Resultat<FournisseurDto>> ModifierCoordonneesBancairesAsync(Guid societeId, Guid fournisseurId, string? coordonnees, CancellationToken ct)
    {
        var fournisseur = await depot.TrouverFournisseurAsync(societeId, fournisseurId, ct);
        if (fournisseur is null)
        {
            return Erreur.Introuvable("Fournisseur");
        }

        ExigerMotif("modifier des coordonnées bancaires");
        fournisseur.ModifierCoordonneesBancaires(coordonnees, Acteur());
        await depot.EnregistrerAsync(ct);
        return FournisseurDto.De(fournisseur);
    }

    public async Task<Resultat<FournisseurDto>> ValiderFournisseurAsync(Guid societeId, Guid fournisseurId, CancellationToken ct)
    {
        var fournisseur = await depot.TrouverFournisseurAsync(societeId, fournisseurId, ct);
        if (fournisseur is null)
        {
            return Erreur.Introuvable("Fournisseur");
        }

        fournisseur.Valider(Acteur(), Maintenant());
        await depot.EnregistrerAsync(ct);
        return FournisseurDto.De(fournisseur);
    }

    public async Task<Resultat<IReadOnlyList<BonCommandeDto>>> ListerBonsCommandeAsync(Guid societeId, CancellationToken ct)
        => Visible(societeId) ? Resultat<IReadOnlyList<BonCommandeDto>>.Succes((await depot.ListerBonsCommandeAsync(societeId, ct)).Select(BonCommandeDto.De).ToList()) : Erreur.Introuvable("Société");

    public async Task<Resultat<BonCommandeDto>> TrouverBonCommandeAsync(Guid societeId, Guid id, CancellationToken ct)
        => await depot.TrouverBonCommandeAsync(societeId, id, ct) is { } bc ? BonCommandeDto.De(bc) : Erreur.Introuvable("Bon de commande");

    public async Task<Resultat<BonCommandeDto>> CreerBonCommandeAsync(CreerBonCommandeCommande c, CancellationToken ct)
    {
        var fournisseur = await depot.TrouverFournisseurAsync(c.SocieteId, c.FournisseurId, ct);
        if (fournisseur is null)
        {
            return Erreur.Introuvable("Fournisseur");
        }

        var site = await sites.TrouverAsync(c.SocieteId, c.SiteLivraisonId, ct);
        if (site is not { Actif: true })
        {
            return Erreur.Validation("Site de livraison introuvable ou inactif.");
        }

        var lignes = new List<LigneDemandee>();
        foreach (var l in c.Lignes)
        {
            var article = await articles.TrouverAsync(c.SocieteId, l.ArticleId, ct);
            if (article is not { Actif: true })
            {
                return Erreur.Validation($"Article {l.ArticleId} introuvable ou inactif.");
            }

            lignes.Add(new LigneDemandee(article.Id, $"{article.Sku} — {article.Designation}", l.Quantite, l.PrixUnitaire));
        }

        var societe = (await societes.TrouverAsync(c.SocieteId, ct))!;
        var numero = await numeroteur.ProchainNumeroAsync(c.SocieteId, societe.Code, "BC", Maintenant().Year, ct);
        var bc = BonCommande.Creer(fournisseur, numero, site.Id, lignes, Acteur(), Maintenant(), new Devise(societe.DeviseParDefaut));
        depot.Ajouter(bc);
        await depot.EnregistrerAsync(ct);
        return BonCommandeDto.De(bc);
    }

    /// <summary>
    /// Validation simple par une autre personne (RM-007). Le circuit à seuils (ACH → DIR, PDG au-delà de 500 000)
    /// sera branché sur le moteur de validation persistant (F-11).
    /// </summary>
    public async Task<Resultat<BonCommandeDto>> ValiderBonCommandeAsync(Guid societeId, Guid id, CancellationToken ct)
    {
        var bc = await depot.TrouverBonCommandeAsync(societeId, id, ct);
        if (bc is null)
        {
            return Erreur.Introuvable("Bon de commande");
        }

        bc.Valider(Acteur(), Maintenant());
        await depot.EnregistrerAsync(ct);
        return BonCommandeDto.De(bc);
    }

    public async Task<Resultat<BonCommandeDto>> AnnulerBonCommandeAsync(Guid societeId, Guid id, CancellationToken ct)
    {
        var bc = await depot.TrouverBonCommandeAsync(societeId, id, ct);
        if (bc is null)
        {
            return Erreur.Introuvable("Bon de commande");
        }

        bc.Annuler(contexte.Motif);
        await depot.EnregistrerAsync(ct);
        return BonCommandeDto.De(bc);
    }

    /// <summary>
    /// Réception : met à jour le bon de commande et publie l'événement qui créera les entrées de stock, dans la même
    /// transaction (outbox). Le stock est donc mis à jour quelques secondes après, une seule fois.
    /// </summary>
    public async Task<Resultat<ReceptionDto>> RecevoirAsync(Guid societeId, Guid bonCommandeId, IReadOnlyList<QuantiteLigne> quantites, CancellationToken ct)
    {
        var bc = await depot.TrouverBonCommandeAsync(societeId, bonCommandeId, ct);
        if (bc is null)
        {
            return Erreur.Introuvable("Bon de commande");
        }

        var societe = (await societes.TrouverAsync(societeId, ct))!;
        var numero = await numeroteur.ProchainNumeroAsync(societeId, societe.Code, "REC", Maintenant().Year, ct);
        var reception = bc.Recevoir(numero, quantites, Acteur(), Maintenant());
        depot.Ajouter(reception);
        depot.Publier(new ReceptionEnregistreeIntegration(reception.Id, societeId, reception.SiteId, reception.Numero, reception.RecuParId, contexte.CorrelationId,
            reception.Lignes.Select(l => new LigneReceptionIntegration(l.ArticleId, l.Quantite, l.CoutUnitaire)).ToList()));
        await depot.EnregistrerAsync(ct);
        return new ReceptionDto(reception.Id, reception.Numero, bc.Id, reception.SiteId, reception.RecuParId, reception.DateUtc,
            reception.Lignes.Select(l => new LigneReceptionDto(l.LigneBonCommandeId, l.ArticleId, l.Quantite, l.CoutUnitaire)).ToList());
    }

    public async Task<Resultat<FactureDto>> SaisirFactureAsync(SaisirFactureCommande c, CancellationToken ct)
    {
        var bc = await depot.TrouverBonCommandeAsync(c.SocieteId, c.BonCommandeId, ct);
        if (bc is null)
        {
            return Erreur.Introuvable("Bon de commande");
        }

        if (await depot.FactureExisteAsync(bc.FournisseurId, c.NumeroFournisseur.Trim().ToUpperInvariant(), ct))
        {
            return Erreur.Conflit($"La facture « {c.NumeroFournisseur} » de ce fournisseur est déjà saisie.");
        }

        var tolerance = decimal.Parse(await parametres.ValeurAsync(c.SocieteId, ClesParametres.ToleranceRapprochementPrix, ct), NumberStyles.Number, CultureInfo.InvariantCulture);
        var facture = FactureFournisseur.Saisir(bc, c.NumeroFournisseur, c.DateFacture, c.Lignes, await depot.QuantitesFactureesAsync(bc.Id, ct), tolerance, Acteur(), Maintenant());
        depot.Ajouter(facture);
        await depot.EnregistrerAsync(ct);
        return FactureDto.De(facture);
    }

    public async Task<Resultat<FactureDto>> TrouverFactureAsync(Guid societeId, Guid id, CancellationToken ct)
        => await depot.TrouverFactureAsync(societeId, id, ct) is { } f ? FactureDto.De(f) : Erreur.Introuvable("Facture");

    public async Task<Resultat<FactureDto>> AutoriserPaiementAsync(Guid societeId, Guid factureId, CancellationToken ct)
    {
        var facture = await depot.TrouverFactureAsync(societeId, factureId, ct);
        if (facture is null)
        {
            return Erreur.Introuvable("Facture");
        }

        var bc = (await depot.TrouverBonCommandeAsync(societeId, facture.BonCommandeId, ct))!;
        var fournisseur = (await depot.TrouverFournisseurAsync(societeId, facture.FournisseurId, ct))!;
        facture.AutoriserPaiement(Acteur(), bc, await depot.ReceptionnairesAsync(bc.Id, ct), fournisseur, Maintenant());
        await depot.EnregistrerAsync(ct);
        return FactureDto.De(facture);
    }

    private bool Visible(Guid societeId) => contexte.SocietesAutorisees.Contains(societeId);

    private Guid Acteur() => contexte.UtilisateurId ?? throw new RegleMetierException("RM-001", "Opération d'achat sans utilisateur identifié.");

    private void ExigerMotif(string action) => Garde.Verifier(!string.IsNullOrWhiteSpace(contexte.Motif), "RM-001", $"Un motif est obligatoire pour {action} (en-tête X-Motif).");

    private DateTime Maintenant()
    {
        var d = horloge.MaintenantUtc.UtcDateTime;
        return new DateTime(d.Ticks - (d.Ticks % TimeSpan.TicksPerMillisecond), DateTimeKind.Utc);
    }
}
