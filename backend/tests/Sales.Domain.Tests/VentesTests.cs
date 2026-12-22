using KdBusiness.Sales.Domain;
using KdBusiness.SharedKernel;

namespace Sales.Domain.Tests;

public class VentesTests
{
    private static readonly Guid Societe = Guid.CreateVersion7();
    private static readonly Guid Site = Guid.CreateVersion7();
    private static readonly Guid Ciment = Guid.CreateVersion7();
    private static readonly Guid Fer = Guid.CreateVersion7();
    private static readonly Guid Vendeur = Guid.CreateVersion7();
    private static readonly Guid Directeur = Guid.CreateVersion7();
    private static readonly DateTime T0 = new(2027, 1, 10, 9, 0, 0, DateTimeKind.Utc);
    private static readonly SeuilsRemise Seuils = new(5m, 10m, 50_000m);
    private static readonly IReadOnlyDictionary<Guid, decimal> Couts = new Dictionary<Guid, decimal> { [Ciment] = 410m, [Fer] = 48m };

    private static string Regle(Action action) => Assert.Throws<RegleMetierException>(action).Regle;

    /// <summary>10 sacs de ciment à 450 + 2 barres de fer (21,32 kg) à 55 le kg.</summary>
    private static Vente Vente(decimal remise = 0m, Guid? client = null, decimal tauxTaxe = 0m) => KdBusiness.Sales.Domain.Vente.Creer(Societe, "KDM-VTE-2027-000001", Site, client,
        TypeVente.Detail, Devise.MRU,
        [new LigneDemandeeVente(Ciment, "Ciment CPJ 45", 10m, "SAC", 10m, 450m, tauxTaxe), new LigneDemandeeVente(Fer, "Fer Ø12", 2m, "BAR", 21.32m, 55m, tauxTaxe)],
        remise, Seuils, Vendeur, T0);

    [Fact]
    public void Totaux_ArrondisParLigne_RM005()
    {
        var v = Vente(remise: 3m, tauxTaxe: 16m);

        Assert.Equal(4_500m + 1_172.60m, v.MontantBrutHT);
        Assert.Equal(135m + 35.18m, v.RemiseTotale); // 3 % par ligne, arrondi à 2 décimales
        Assert.Equal(v.MontantBrutHT - v.RemiseTotale, v.TotalHT);
        Assert.Equal(698.40m + 181.99m, v.TotalTaxe); // 16 % de 4 365 et de 1 137,42
        Assert.Equal(v.TotalHT + v.TotalTaxe, v.TotalTTC);
        Assert.Equal(StatutVente.Brouillon, v.Statut);
    }

    [Fact]
    public void Remise_DansLePlafondDuVendeur_PasDeValidation()
        => Assert.Equal(StatutVente.Brouillon, Vente(remise: 5m).Statut);

    [Fact]
    public void Remise_AuDelaDuPlafondVendeur_ValideeParUnAutre_RM302_RM007()
    {
        var v = Vente(remise: 8m);

        Assert.Equal(StatutVente.EnAttenteValidation, v.Statut);
        Assert.False(v.RemiseExigePdg);
        Assert.Equal("RM-302", Regle(() => v.Finaliser([new ReglementDemande(MoyenReglement.Especes, v.TotalTTC, Guid.NewGuid())], Couts, Vendeur, T0)));
        Assert.Equal("RM-007", Regle(() => v.ValiderRemise(Vendeur, validateurEstPdg: true)));
        v.ValiderRemise(Directeur, validateurEstPdg: false);
        Assert.Equal(StatutVente.Brouillon, v.Statut);
        Assert.Equal(Directeur, v.RemiseValideeParId);
    }

    [Theory]
    [InlineData(10.01)]
    public void Remise_AuDelaDuSeuilPdg_SeulLePdg(decimal remise)
    {
        var v = Vente(remise: remise);

        Assert.True(v.RemiseExigePdg);
        Assert.Equal("RM-302", Regle(() => v.ValiderRemise(Directeur, validateurEstPdg: false)));
        v.ValiderRemise(Directeur, validateurEstPdg: true);
    }

    [Fact]
    public void Remise_EnMontantAuDelaDuSeuil_SeulLePdg()
    {
        var v = KdBusiness.Sales.Domain.Vente.Creer(Societe, "N", Site, null, TypeVente.Gros, Devise.MRU,
            [new LigneDemandeeVente(Ciment, "Ciment", 1_500m, "SAC", 1_500m, 450m, 0m)], 8m, Seuils, Vendeur, T0); // 8 % de 675 000 = 54 000

        Assert.True(v.RemiseExigePdg);
    }

    [Fact]
    public void Finalisation_PaiementMixte_FigeLeCout()
    {
        var client = Guid.NewGuid();
        var v = Vente(client: client);
        var total = v.TotalTTC; // 5 672,60

        v.Finaliser([
            new ReglementDemande(MoyenReglement.Especes, 2_000m, Guid.NewGuid()),
            new ReglementDemande(MoyenReglement.Bankily, 1_672.60m, Guid.NewGuid()),
            new ReglementDemande(MoyenReglement.Provision, 1_500m),
            new ReglementDemande(MoyenReglement.Credit, total - 5_172.60m),
        ], Couts, Vendeur, T0);

        Assert.Equal(StatutVente.Validee, v.Statut);
        Assert.Equal(1_500m, v.MontantProvision);
        Assert.Equal(500m, v.MontantCredit);
        Assert.Equal(410m, v.Lignes.Single(l => l.ArticleId == Ciment).CoutUnitaire);
        Assert.Equal("RM-301", Regle(() => v.Finaliser([new ReglementDemande(MoyenReglement.Especes, total, Guid.NewGuid())], Couts, Vendeur, T0)));
    }

    [Fact]
    public void Finalisation_SommeDifferenteDuTotal_Refusee_RM301()
    {
        var v = Vente();

        Assert.Equal("RM-301", Regle(() => v.Finaliser([new ReglementDemande(MoyenReglement.Especes, v.TotalTTC - 0.01m, Guid.NewGuid())], Couts, Vendeur, T0)));
        Assert.Equal(StatutVente.Brouillon, v.Statut);
    }

    [Fact]
    public void Finalisation_EspecesSansEncaissement_Refusee_RM301()
    {
        var v = Vente();
        Assert.Equal("RM-301", Regle(() => v.Finaliser([new ReglementDemande(MoyenReglement.Especes, v.TotalTTC)], Couts, Vendeur, T0)));
    }

    [Fact]
    public void Finalisation_ProvisionOuCreditSansClient_Refusee_RM501()
    {
        var v = Vente();
        Assert.Equal("RM-501", Regle(() => v.Finaliser([new ReglementDemande(MoyenReglement.Credit, v.TotalTTC)], Couts, Vendeur, T0)));
    }

    [Fact]
    public void Finalisation_MemeEncaissementDeuxFois_Refusee_RM307()
    {
        var v = Vente();
        var enc = Guid.NewGuid();
        Assert.Equal("RM-307", Regle(() => v.Finaliser([new ReglementDemande(MoyenReglement.Especes, 1_000m, enc), new ReglementDemande(MoyenReglement.Especes, v.TotalTTC - 1_000m, enc)],
            Couts, Vendeur, T0)));
    }

    [Fact]
    public void VenteSansLigne_Refusee()
        => Assert.Equal("RM-301", Regle(() => KdBusiness.Sales.Domain.Vente.Creer(Societe, "N", Site, null, TypeVente.Detail, Devise.MRU, [], 0m, Seuils, Vendeur, T0)));
}
