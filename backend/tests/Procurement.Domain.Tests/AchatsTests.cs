using KdBusiness.Procurement.Domain;
using KdBusiness.SharedKernel;

namespace Procurement.Domain.Tests;

public class AchatsTests
{
    private static readonly Guid Societe = Guid.CreateVersion7();
    private static readonly Guid Site = Guid.CreateVersion7();
    private static readonly Guid Ciment = Guid.CreateVersion7();
    private static readonly Guid Fer = Guid.CreateVersion7();
    private static readonly DateTime T0 = new(2027, 1, 10, 8, 0, 0, DateTimeKind.Utc);

    // Quatre personnes distinctes, comme l'exige la séparation des tâches.
    private static readonly Guid Acheteur = Guid.CreateVersion7();
    private static readonly Guid Directeur = Guid.CreateVersion7();
    private static readonly Guid Magasinier = Guid.CreateVersion7();
    private static readonly Guid Comptable = Guid.CreateVersion7();
    private static readonly Guid Financier = Guid.CreateVersion7();

    private static Fournisseur FournisseurValide()
    {
        var f = Fournisseur.Creer(Societe, "sococim", "SOCOCIM", Acheteur, coordonneesBancaires: "MR13 0001 0002 0003 1234");
        f.Valider(Financier, T0);
        return f;
    }

    private static BonCommande BcValide(Fournisseur? f = null)
    {
        var bc = BonCommande.Creer(f ?? FournisseurValide(), "KDM-BC-2027-000001", Site,
            [new LigneDemandee(Ciment, "Ciment CPJ 45", 100m, 450m), new LigneDemandee(Fer, "Fer Ø12", 1000m, 52m)], Acheteur, T0);
        bc.Valider(Directeur, T0);
        return bc;
    }

    private static Guid Ligne(BonCommande bc, Guid article) => bc.Lignes.Single(l => l.ArticleId == article).Id;

    private static BonCommande BcRecu()
    {
        var bc = BcValide();
        bc.Recevoir("REC-1", [new QuantiteLigne(Ligne(bc, Ciment), 100m), new QuantiteLigne(Ligne(bc, Fer), 600m)], Magasinier, T0);
        return bc;
    }

    [Fact]
    public void Fournisseur_NouveauEstEnAttente_EtNePeutPasEtreValideParSonCreateur_RM204()
    {
        var f = Fournisseur.Creer(Societe, "x", "X", Acheteur);
        Assert.Equal(StatutFournisseur.EnAttenteValidation, f.Statut);
        Assert.Equal("RM-007", Assert.Throws<RegleMetierException>(() => f.Valider(Acheteur, T0)).Regle);
        f.Valider(Financier, T0);
        Assert.True(f.EstActif);
    }

    [Fact]
    public void Fournisseur_ChangementDeRib_RepasseEnAttente_ValideParUnAutre_RM204()
    {
        var f = FournisseurValide();
        f.ModifierCoordonneesBancaires("MR13 9999 9999 9999 6666", Comptable);
        Assert.Equal(StatutFournisseur.EnAttenteValidation, f.Statut);
        Assert.Equal("RM-007", Assert.Throws<RegleMetierException>(() => f.Valider(Comptable, T0)).Regle);
        f.Valider(Financier, T0);
        Assert.True(f.EstActif);
    }

    [Fact]
    public void Fournisseur_CoordonneesMasquees()
        => Assert.Equal("••••••••••••••••••••1234", FournisseurValide().CoordonneesMasquees);

    [Fact]
    public void BonCommande_FournisseurNonValide_EstRefuse_RM204()
    {
        var f = Fournisseur.Creer(Societe, "x", "X", Acheteur);
        Assert.Equal("RM-204", Assert.Throws<RegleMetierException>(() =>
            BonCommande.Creer(f, "N", Site, [new LigneDemandee(Ciment, "Ciment", 1m, 1m)], Acheteur, T0)).Regle);
    }

    [Fact]
    public void BonCommande_TotalEtValidationParUnAutre_RM007()
    {
        var bc = BonCommande.Creer(FournisseurValide(), "N", Site, [new LigneDemandee(Ciment, "Ciment", 100m, 450m)], Acheteur, T0);
        Assert.Equal(Montant.Mru(45_000m), bc.Total);
        Assert.Equal("RM-007", Assert.Throws<RegleMetierException>(() => bc.Valider(Acheteur, T0)).Regle);
        bc.Valider(Directeur, T0);
        Assert.Equal(StatutBonCommande.Valide, bc.Statut);
    }

    [Fact]
    public void Reception_ParLAcheteurOuLeValideur_EstRefusee_RM203()
    {
        var bc = BcValide();
        Assert.Equal("RM-203", Assert.Throws<RegleMetierException>(() => bc.Recevoir("R", [new QuantiteLigne(Ligne(bc, Ciment), 1m)], Acheteur, T0)).Regle);
        Assert.Equal("RM-203", Assert.Throws<RegleMetierException>(() => bc.Recevoir("R", [new QuantiteLigne(Ligne(bc, Ciment), 1m)], Directeur, T0)).Regle);
    }

    [Fact]
    public void Reception_NonValidee_EstRefusee()
    {
        var bc = BonCommande.Creer(FournisseurValide(), "N", Site, [new LigneDemandee(Ciment, "Ciment", 1m, 1m)], Acheteur, T0);
        Assert.Throws<RegleMetierException>(() => bc.Recevoir("R", [new QuantiteLigne(bc.Lignes.Single().Id, 1m)], Magasinier, T0));
    }

    [Fact]
    public void Reception_PartiellePuisComplete_EtJamaisAuDelaDeLaCommande_RM202()
    {
        var bc = BcValide();
        var r1 = bc.Recevoir("R1", [new QuantiteLigne(Ligne(bc, Fer), 600m)], Magasinier, T0);
        Assert.Equal(StatutBonCommande.PartiellementRecu, bc.Statut);
        Assert.Equal(52m, Assert.Single(r1.Lignes).CoutUnitaire);
        Assert.Equal(Site, r1.SiteId);

        Assert.Equal("RM-202", Assert.Throws<RegleMetierException>(() => bc.Recevoir("R2", [new QuantiteLigne(Ligne(bc, Fer), 401m)], Magasinier, T0)).Regle);
        bc.Recevoir("R2", [new QuantiteLigne(Ligne(bc, Fer), 400m), new QuantiteLigne(Ligne(bc, Ciment), 100m)], Magasinier, T0);
        Assert.Equal(StatutBonCommande.Recu, bc.Statut);
        Assert.Throws<RegleMetierException>(() => bc.Annuler("Trop tard"));
    }

    [Fact]
    public void Rapprochement_FactureConforme_EstRapprochee_RM202()
    {
        var bc = BcRecu();
        var facture = FactureFournisseur.Saisir(bc, "f-001", new DateOnly(2027, 1, 12),
            [new LigneFactureSaisie(Ligne(bc, Ciment), 100m, 450m), new LigneFactureSaisie(Ligne(bc, Fer), 600m, 52m)], new Dictionary<Guid, decimal>(), 0m, Comptable, T0);
        Assert.Equal(StatutFacture.Rapprochee, facture.Statut);
        Assert.Equal(Montant.Mru(76_200m), facture.Total);
        Assert.Null(facture.Ecarts);
        Assert.Equal(1, bc.NombreFactures);
    }

    [Fact]
    public void Rapprochement_QuantiteNonRecueOuPrixGonfle_EstEnEcart_RM202()
    {
        var bc = BcRecu();
        var facture = FactureFournisseur.Saisir(bc, "F-002", new DateOnly(2027, 1, 12),
            [new LigneFactureSaisie(Ligne(bc, Fer), 1000m, 52m), new LigneFactureSaisie(Ligne(bc, Ciment), 100m, 470m)], new Dictionary<Guid, decimal>(), 0m, Comptable, T0);
        Assert.Equal(StatutFacture.EnEcart, facture.Statut);
        Assert.Contains("Quantite", facture.Ecarts!, StringComparison.Ordinal);
        Assert.Contains("Prix", facture.Ecarts!, StringComparison.Ordinal);
    }

    [Fact]
    public void Rapprochement_CumulAvecLesFacturesPrecedentes()
    {
        var bc = BcRecu();
        var deja = new Dictionary<Guid, decimal> { [Ligne(bc, Ciment)] = 60m };
        var ecarts = Rapprochement3Voies.Evaluer(bc, [new LigneFactureSaisie(Ligne(bc, Ciment), 50m, 450m)], deja, 0m);
        Assert.Equal("Quantite", Assert.Single(ecarts).Nature);
    }

    [Fact]
    public void Rapprochement_ToleranceDePrixParametrable()
    {
        var bc = BcRecu();
        Assert.Empty(Rapprochement3Voies.Evaluer(bc, [new LigneFactureSaisie(Ligne(bc, Ciment), 10m, 454.5m)], new Dictionary<Guid, decimal>(), 1m));
        Assert.Single(Rapprochement3Voies.Evaluer(bc, [new LigneFactureSaisie(Ligne(bc, Ciment), 10m, 454.6m)], new Dictionary<Guid, decimal>(), 1m));
    }

    [Fact]
    public void Facture_SansReception_EstRefusee()
    {
        var bc = BcValide();
        Assert.Equal("RM-202", Assert.Throws<RegleMetierException>(() => FactureFournisseur.Saisir(bc, "F", new DateOnly(2027, 1, 12),
            [new LigneFactureSaisie(Ligne(bc, Ciment), 1m, 450m)], new Dictionary<Guid, decimal>(), 0m, Comptable, T0)).Regle);
    }

    [Fact]
    public void AutorisationPaiement_TroisPersonnesDifferentes_RM203()
    {
        var fournisseur = FournisseurValide();
        var bc = BcValide(fournisseur);
        bc.Recevoir("R", [new QuantiteLigne(Ligne(bc, Ciment), 100m)], Magasinier, T0);
        FactureFournisseur NouvelleFacture() => FactureFournisseur.Saisir(bc, $"F-{Guid.NewGuid():N}", new DateOnly(2027, 1, 12),
            [new LigneFactureSaisie(Ligne(bc, Ciment), 1m, 450m)], new Dictionary<Guid, decimal>(), 0m, Comptable, T0);

        Assert.Equal("RM-203", Assert.Throws<RegleMetierException>(() => NouvelleFacture().AutoriserPaiement(Acheteur, bc, [Magasinier], fournisseur, T0)).Regle);
        Assert.Equal("RM-203", Assert.Throws<RegleMetierException>(() => NouvelleFacture().AutoriserPaiement(Magasinier, bc, [Magasinier], fournisseur, T0)).Regle);
        Assert.Equal("RM-007", Assert.Throws<RegleMetierException>(() => NouvelleFacture().AutoriserPaiement(Comptable, bc, [Magasinier], fournisseur, T0)).Regle);

        var facture = NouvelleFacture();
        facture.AutoriserPaiement(Financier, bc, [Magasinier], fournisseur, T0);
        Assert.Equal(StatutFacture.PaiementAutorise, facture.Statut);
        Assert.Throws<RegleMetierException>(() => facture.AutoriserPaiement(Financier, bc, [Magasinier], fournisseur, T0));
    }

    [Fact]
    public void AutorisationPaiement_FactureEnEcart_OuRibEnAttente_EstRefusee_RM202_RM204()
    {
        var fournisseur = FournisseurValide();
        var bc = BcValide(fournisseur);
        bc.Recevoir("R", [new QuantiteLigne(Ligne(bc, Ciment), 10m)], Magasinier, T0);
        var enEcart = FactureFournisseur.Saisir(bc, "F-1", new DateOnly(2027, 1, 12), [new LigneFactureSaisie(Ligne(bc, Ciment), 20m, 450m)],
            new Dictionary<Guid, decimal>(), 0m, Comptable, T0);
        Assert.Equal("RM-202", Assert.Throws<RegleMetierException>(() => enEcart.AutoriserPaiement(Financier, bc, [Magasinier], fournisseur, T0)).Regle);

        var conforme = FactureFournisseur.Saisir(bc, "F-2", new DateOnly(2027, 1, 12), [new LigneFactureSaisie(Ligne(bc, Ciment), 5m, 450m)],
            new Dictionary<Guid, decimal>(), 0m, Comptable, T0);
        fournisseur.ModifierCoordonneesBancaires("MR13 6666", Acheteur);
        Assert.Equal("RM-204", Assert.Throws<RegleMetierException>(() => conforme.AutoriserPaiement(Financier, bc, [Magasinier], fournisseur, T0)).Regle);
    }
}
