using System.Globalization;
using KdBusiness.Contracts.Catalog;
using KdBusiness.Contracts.Configuration;
using KdBusiness.Contracts.Identity;
using KdBusiness.Contracts.Inventory;
using KdBusiness.Contracts.Organization;
using KdBusiness.Contracts.Payments;
using KdBusiness.Sales.Domain;
using KdBusiness.SharedKernel;

namespace KdBusiness.Sales.Application;

/// <param name="Unite">Unité de saisie (unité de base si absente), convertie selon RM-105.</param>
public sealed record LigneSaisie(Guid ArticleId, decimal Quantite, string? Unite);

public sealed record CreerVenteCommande(Guid SocieteId, Guid SiteId, Guid? ClientId, TypeVente Type, IReadOnlyList<LigneSaisie> Lignes, decimal RemisePourcent);

public sealed record LigneVenteDto(Guid ArticleId, string Designation, decimal Quantite, string Unite, decimal QuantiteBase, decimal PrixUnitaire, decimal MontantBrutHT,
    decimal Remise, decimal MontantHT, decimal TauxTaxe, decimal Taxe, decimal CoutUnitaire);

public sealed record ReglementDto(string Moyen, decimal Montant, Guid? EncaissementId);

public sealed record VenteDto(Guid Id, string Numero, Guid SiteId, Guid? ClientId, string Type, string Statut, string Devise, decimal RemisePourcent, bool RemiseExigePdg,
    decimal MontantBrutHT, decimal RemiseTotale, decimal TotalHT, decimal TotalTaxe, decimal TotalTTC, Guid VendeurId, Guid? RemiseValideeParId, Guid? FinaliseeParId,
    DateTime CreeLeUtc, DateTime? ValideeLeUtc, string? MotifAnnulation, IReadOnlyList<LigneVenteDto> Lignes, IReadOnlyList<ReglementDto> Reglements)
{
    public static VenteDto De(Vente v) => new(v.Id, v.Numero, v.SiteId, v.ClientId, v.Type.ToString(), v.Statut.ToString(), v.Devise, v.RemisePourcent, v.RemiseExigePdg,
        v.MontantBrutHT, v.RemiseTotale, v.TotalHT, v.TotalTaxe, v.TotalTTC, v.VendeurId, v.RemiseValideeParId, v.FinaliseeParId, v.CreeLeUtc, v.ValideeLeUtc, v.MotifAnnulation,
        v.Lignes.Select(l => new LigneVenteDto(l.ArticleId, l.Designation, l.Quantite, l.Unite, l.QuantiteBase, l.PrixUnitaire, l.MontantBrutHT, l.Remise, l.MontantHT,
            l.TauxTaxe, l.Taxe, l.CoutUnitaire)).ToList(),
        v.Reglements.Select(r => new ReglementDto(r.Moyen.ToString(), r.Montant, r.EncaissementId)).ToList());
}

/// <summary>Ticket de caisse : ce que le client emporte. Heure locale de Nouakchott, montants à 2 décimales.</summary>
public sealed record TicketDto(string Societe, string Site, string Numero, string DateLocale, string Type, IReadOnlyList<string> Lignes, string? Remise, string TotalHT,
    string TotalTaxe, string TotalTTC, IReadOnlyList<string> Reglements, string Vendeur);

/// <summary>
/// Caisse (V-09). Le prix vient TOUJOURS du catalogue (jamais du corps de requête), la remise au-delà du plafond du
/// rôle passe par une autre personne (RM-302), et la finalisation n'enregistre une vente que si chaque franc est
/// prouvé : encaissement confirmé (Paiements), provision consommée ou crédit accordé (RM-501), stock sorti (RM-106).
/// </summary>
public sealed class ServiceCaisse(
    IDepotVentes depot,
    ILectureArticles articles,
    ILectureSites sites,
    ILectureSocietes societes,
    ILectureParametres parametres,
    INumeroteurDocuments numeroteur,
    ILectureEncaissements encaissements,
    IStockVentes stock,
    IContexteExecution contexte,
    IHorloge horloge)
{
    public const int TentativesMax = 5;

    public async Task<Resultat<VenteDto>> CreerAsync(CreerVenteCommande c, CancellationToken ct)
    {
        if (!Visible(c.SocieteId) || await societes.TrouverAsync(c.SocieteId, ct) is not { } societe)
        {
            return Erreur.Introuvable("Société");
        }

        if (await sites.TrouverAsync(c.SocieteId, c.SiteId, ct) is not { Actif: true })
        {
            return Erreur.Validation("Site de vente introuvable ou inactif.");
        }

        if (c.ClientId is { } clientId && await depot.TrouverClientAsync(c.SocieteId, clientId, ct) is null)
        {
            return Erreur.Introuvable("Client");
        }

        var maintenant = Maintenant();
        var typePrix = c.Type == TypeVente.Gros ? "VenteGros" : "VenteDetail";
        var lignes = new List<LigneDemandeeVente>();
        foreach (var l in c.Lignes)
        {
            var article = await articles.TrouverAsync(c.SocieteId, l.ArticleId, ct);
            if (article is not { Actif: true })
            {
                return Erreur.Validation($"Article {l.ArticleId} introuvable ou inactif.");
            }

            var prix = await articles.PrixAsync(c.SocieteId, article.Id, typePrix, maintenant, ct);
            if (prix is null)
            {
                return Erreur.Validation($"L'article {article.Sku} n'a pas de prix « {typePrix} » en vigueur.");
            }

            Garde.Verifier(prix.Devise == societe.DeviseParDefaut, "RM-005", $"Le prix de {article.Sku} n'est pas dans la devise de la société.");
            var unite = string.IsNullOrWhiteSpace(l.Unite) ? article.UniteBase : l.Unite.Trim().ToUpperInvariant();
            lignes.Add(new LigneDemandeeVente(article.Id, $"{article.Sku} — {article.Designation}", l.Quantite, unite, article.VersUniteBase(l.Quantite, unite),
                prix.Valeur, prix.TauxTaxe));
        }

        // Contrôle préalable : ne pas laisser encaisser une vente que le stock refusera à la finalisation.
        var manquants = await stock.ArticlesInsuffisantsAsync(c.SocieteId, c.SiteId, lignes.Select(l => new LigneSortieVente(l.ArticleId, l.QuantiteBase)).ToList(), ct);
        if (manquants.Count > 0)
        {
            var noms = string.Join(", ", lignes.Where(l => manquants.Contains(l.ArticleId)).Select(l => l.Designation).Distinct());
            throw new RegleMetierException("RM-106", $"Stock insuffisant sur ce site pour : {noms}.");
        }

        var seuils = new SeuilsRemise(await DecimalAsync(c.SocieteId, ClesParametres.RemisePlafondVendeurPourcent, ct),
            await DecimalAsync(c.SocieteId, ClesParametres.RemiseSeuilPdgPourcent, ct), await DecimalAsync(c.SocieteId, ClesParametres.RemiseSeuilPdgMontant, ct));
        var numero = await numeroteur.ProchainNumeroAsync(c.SocieteId, societe.Code, "VTE", maintenant.Year, ct);
        var vente = Vente.Creer(c.SocieteId, numero, c.SiteId, c.ClientId, c.Type, new Devise(societe.DeviseParDefaut), lignes, c.RemisePourcent, seuils, Acteur(), maintenant);
        depot.Ajouter(vente);
        await depot.EnregistrerAsync(ct);
        return VenteDto.De(vente);
    }

    public async Task<Resultat<VenteDto>> TrouverAsync(Guid societeId, Guid id, CancellationToken ct)
        => await depot.TrouverVenteAsync(societeId, id, ct) is { } v ? VenteDto.De(v) : Erreur.Introuvable("Vente");

    /// <summary>Sans filtre : les ventes des dernières 24 h. Avec un statut : toutes les ventes de ce statut (file des remises en attente).</summary>
    public async Task<Resultat<IReadOnlyList<VenteDto>>> ListerAsync(Guid societeId, StatutVente? statut, CancellationToken ct)
        => Visible(societeId)
            ? Resultat<IReadOnlyList<VenteDto>>.Succes((await depot.ListerVentesAsync(societeId, statut is null ? Maintenant().AddDays(-1) : DateTime.MinValue, statut, ct))
                .Select(VenteDto.De).ToList())
            : Erreur.Introuvable("Société");

    public async Task<Resultat<VenteDto>> AnnulerAsync(Guid societeId, Guid id, CancellationToken ct)
    {
        var vente = Visible(societeId) ? await depot.TrouverVenteAsync(societeId, id, ct) : null;
        if (vente is null)
        {
            return Erreur.Introuvable("Vente");
        }

        // L'argent déjà reçu (ou en route) pour cette vente ne doit pas rester sans vente : on l'utilise, on ne l'efface pas.
        Garde.Verifier(vente.Statut is StatutVente.Brouillon or StatutVente.EnAttenteValidation, "RM-302",
            "Une vente finalisée ne s'annule pas ici : passer par un retour ou un avoir.");
        var encaissementsVente = await encaissements.DuDocumentAsync(societeId, "Vente", vente.Numero, ct);
        Garde.Verifier(encaissementsVente.All(e => e.Statut == "Echoue"), "RM-307",
            "Cette vente a un encaissement confirmé ou en attente : la finaliser, ou traiter d'abord le remboursement de l'encaissement.");
        vente.AnnulerBrouillon(contexte.Motif ?? string.Empty);
        try
        {
            await depot.EnregistrerAsync(ct);
        }
        catch (ConflitConcurrenceException)
        {
            return Erreur.Conflit("Vente modifiée entre-temps (finalisée ?) : relire.");
        }

        return VenteDto.De(vente);
    }

    public async Task<Resultat<VenteDto>> ValiderRemiseAsync(Guid societeId, Guid id, CancellationToken ct)
    {
        var vente = await depot.TrouverVenteAsync(societeId, id, ct);
        if (vente is null)
        {
            return Erreur.Introuvable("Vente");
        }

        vente.ValiderRemise(Acteur(), contexte.Permissions.Contains(CodesPermission.RemisesValiderMajeur));
        await depot.EnregistrerAsync(ct);
        return VenteDto.De(vente);
    }

    /// <summary>
    /// Finalisation en trois temps. (1) Contrôles sans écriture : encaissements confirmés et destinés à CETTE vente,
    /// provision suffisante, crédit accordé. (2) Sortie de stock (module Stock, idempotente) : le dernier article ne
    /// part qu'une fois (RM-106). (3) Écriture de la vente, de la consommation de provision et de l'échéance de crédit
    /// dans UNE transaction, avec nouvelles tentatives sur conflit. Si (3) échoue après (2) — course perdue sur la même
    /// provision ou le même plafond — la sortie est contrepassée et la vente abandonnée avec son motif.
    /// </summary>
    public async Task<Resultat<VenteDto>> FinaliserAsync(Guid societeId, Guid id, IReadOnlyList<ReglementDemande> reglements, CancellationToken ct)
    {
        var acteur = Acteur();
        var vente = await depot.TrouverVenteAsync(societeId, id, ct);
        if (vente is null)
        {
            return Erreur.Introuvable("Vente");
        }

        var jours = (int)await DecimalAsync(societeId, ClesParametres.CreditEcheanceJours, ct);
        await AppliquerAsync(vente, reglements, new Dictionary<Guid, decimal>(), acteur, jours, ct); // (1) à blanc : lève l'erreur métier avant toute sortie
        depot.Reinitialiser();

        var sorties = await stock.SortirAsync(societeId, vente.SiteId, vente.Numero,
            vente.Lignes.Select(l => new LigneSortieVente(l.ArticleId, l.QuantiteBase)).ToList(), acteur, $"Vente {vente.Numero}", ct);
        var couts = sorties.GroupBy(s => s.ArticleId).ToDictionary(g => g.Key, g => g.First().CoutUnitaire);

        string? echec = null;
        for (var tentative = 1; tentative <= TentativesMax; tentative++)
        {
            var aJour = (await depot.TrouverVenteAsync(societeId, id, ct))!;
            try
            {
                await AppliquerAsync(aJour, reglements, couts, acteur, jours, ct);
                await depot.EnregistrerAsync(ct);
                return VenteDto.De(aJour);
            }
            catch (ConflitConcurrenceException)
            {
                depot.Reinitialiser();
                echec = "Caisse très sollicitée : la vente n'a pas pu être enregistrée.";
            }
            catch (RegleMetierException ex)
            {
                depot.Reinitialiser();
                echec = ex.Message;
                await CompenserAsync(societeId, id, echec, ct);
                throw;
            }
        }

        await CompenserAsync(societeId, id, echec!, ct);
        return Erreur.Conflit(echec!);
    }

    public async Task<Resultat<TicketDto>> TicketAsync(Guid societeId, Guid id, CancellationToken ct)
    {
        var v = await depot.TrouverVenteAsync(societeId, id, ct);
        if (v is null)
        {
            return Erreur.Introuvable("Vente");
        }

        Garde.Verifier(v.Statut == StatutVente.Validee, "RM-301", "Le ticket n'existe que pour une vente finalisée.");
        var societe = (await societes.TrouverAsync(societeId, ct))!;
        var site = await sites.TrouverAsync(societeId, v.SiteId, ct);
        var local = HeureMetier.VersLocal(new DateTimeOffset(v.ValideeLeUtc!.Value, TimeSpan.Zero), HeureMetier.Fuseau(societe.Fuseau));
        string M(decimal montant) => montant.ToString("N2", CultureInfo.GetCultureInfo("fr-FR"));
        return new TicketDto(societe.RaisonSociale, site?.Nom ?? string.Empty, v.Numero, local.ToString("dd/MM/yyyy HH:mm", CultureInfo.InvariantCulture), v.Type.ToString(),
            v.Lignes.Select(l => $"{l.Designation} : {l.Quantite.ToString("0.####", CultureInfo.InvariantCulture)} {l.Unite} = {M(l.MontantBrutHT)}").ToList(),
            v.RemiseTotale > 0m ? $"Remise {v.RemisePourcent.ToString("0.##", CultureInfo.InvariantCulture)} % : -{M(v.RemiseTotale)}" : null,
            M(v.TotalHT), M(v.TotalTaxe), $"{M(v.TotalTTC)} {v.Devise}",
            v.Reglements.Select(r => $"{r.Moyen} : {M(r.Montant)}").ToList(), v.VendeurId.ToString("N")[..8]);
    }

    /// <summary>Contrôles et écritures du module Ventes pour une finalisation (sans enregistrer).</summary>
    private async Task AppliquerAsync(Vente vente, IReadOnlyList<ReglementDemande> reglements, IReadOnlyDictionary<Guid, decimal> couts, Guid acteur, int joursEcheance,
        CancellationToken ct)
    {
        Garde.Verifier(vente.Statut == StatutVente.Brouillon, vente.Statut == StatutVente.EnAttenteValidation ? "RM-302" : "RM-301",
            vente.Statut == StatutVente.EnAttenteValidation ? "La remise de cette vente attend une validation." : "Cette vente est déjà finalisée ou annulée.");
        var maintenant = Maintenant();

        foreach (var r in reglements.Where(r => r.EncaissementId is not null))
        {
            var e = await encaissements.TrouverAsync(vente.SocieteId, r.EncaissementId!.Value, ct);
            Garde.Verifier(e is not null && e.Statut == "Confirme", "RM-307", "Encaissement introuvable ou non confirmé : l'argent n'est pas prouvé.");
            Garde.Verifier(e!.Moyen == r.Moyen.ToString() && e.Montant == r.Montant, "RM-307", $"L'encaissement {e.Numero} ne correspond pas au règlement (moyen ou montant).");
            Garde.Verifier(e.DocumentReference == vente.Numero, "RM-307", $"L'encaissement {e.Numero} a été fait pour un autre document que la vente {vente.Numero}.");
            Garde.Verifier(!await depot.EncaissementDejaUtiliseAsync(e.Id, ct), "RM-307", $"L'encaissement {e.Numero} a déjà réglé une vente.");
        }

        var provision = reglements.Where(r => r.Moyen == MoyenReglement.Provision).Sum(r => r.Montant);
        if (provision > 0m && vente.ClientId is { } clientProvision)
        {
            var solde = await depot.TrouverSoldeAsync(vente.SocieteId, clientProvision, ct)
                ?? throw new RegleMetierException("RM-503", "Ce client n'a pas de provision.");
            depot.Ajouter(solde.Consommer(provision, ServiceProvisions.DocumentVente, vente.Numero, $"Règlement de la vente {vente.Numero}", acteur, maintenant,
                contexte.CorrelationId));
        }

        var credit = reglements.Where(r => r.Moyen == MoyenReglement.Credit).Sum(r => r.Montant);
        if (credit > 0m && vente.ClientId is { } clientCredit)
        {
            var client = (await depot.TrouverClientAsync(vente.SocieteId, clientCredit, ct))!;
            var derogation = (await depot.DerogationsActivesAsync(vente.SocieteId, clientCredit, ct)).Where(d => d.Couvre(credit, maintenant)).MinBy(d => d.Montant);
            var controle = RegleCredit.Controler(client, await depot.EncoursCreditAsync(vente.SocieteId, clientCredit, ct), credit, maintenant, derogation);
            client.EnregistrerVenteCredit(controle);
            if (controle.Decision == DecisionCredit.AccordeParDerogation)
            {
                derogation!.Utiliser(credit, vente.Numero, maintenant);
            }

            var jour = HeureMetier.JourneeLocale(new DateTimeOffset(maintenant, TimeSpan.Zero), HeureMetier.Fuseau());
            depot.Ajouter(new EcheanceCredit(vente, credit, jour.AddDays(joursEcheance)));
        }

        vente.Finaliser(reglements, couts, acteur, maintenant);
    }

    private async Task CompenserAsync(Guid societeId, Guid id, string motif, CancellationToken ct)
    {
        var vente = (await depot.TrouverVenteAsync(societeId, id, ct))!;
        if (vente.Statut == StatutVente.Validee)
        {
            // Une finalisation concurrente de la MÊME vente a gagné : sa sortie de stock est la bonne, on n'y touche pas.
            return;
        }

        await stock.AnnulerSortieAsync(societeId, vente.Numero, $"Vente {vente.Numero} non finalisée : {motif}", ct);
        vente.AbandonnerFinalisation(motif);
        await depot.EnregistrerAsync(ct);
    }

    private async Task<decimal> DecimalAsync(Guid societeId, string cle, CancellationToken ct)
        => decimal.Parse(await parametres.ValeurAsync(societeId, cle, ct), NumberStyles.Number, CultureInfo.InvariantCulture);

    private bool Visible(Guid societeId) => contexte.SocietesAutorisees.Contains(societeId);

    private Guid Acteur() => contexte.UtilisateurId ?? throw new RegleMetierException("RM-001", "Opération sans utilisateur identifié.");

    private DateTime Maintenant() => Horodatage.Tronquer(horloge);
}
