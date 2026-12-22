using KdBusiness.Sales.Domain;
using KdBusiness.SharedKernel;

namespace Sales.Domain.Tests;

public class ProvisionsTests
{
    private static readonly DateTime T0 = new(2027, 1, 10, 8, 0, 0, DateTimeKind.Utc);
    private static readonly Guid Caissier = Guid.CreateVersion7();
    private static readonly Guid Vendeur = Guid.CreateVersion7();
    private static readonly Guid Financier = Guid.CreateVersion7();
    private static readonly Guid Pdg = Guid.CreateVersion7();
    private const decimal SeuilPdg = 50_000m;

    private static readonly Client Client = KdBusiness.Sales.Domain.Client.Creer(Guid.CreateVersion7(), "C-001", "Ksar", TypeClient.Pro, Devise.MRU, Vendeur, T0);

    private static string Regle(Action action) => Assert.Throws<RegleMetierException>(action).Regle;

    private static SoldeProvision SoldeDe(decimal montant)
    {
        var s = SoldeProvision.Ouvrir(Client);
        if (montant > 0m)
        {
            s.Deposer(montant, "REC-1", "Versement", Caissier, T0, "c");
        }

        return s;
    }

    [Fact]
    public void ExempleDeReference_RM502_20000_30000_50000_Moins65000_Donne35000()
    {
        var s = SoldeProvision.Ouvrir(Client);
        var mouvements = new List<MouvementProvision>
        {
            s.Deposer(20_000m, "REC-1", "Versement", Caissier, T0, "c"),
            s.Deposer(30_000m, "REC-2", "Versement", Caissier, T0, "c"),
            s.Deposer(50_000m, "REC-3", "Versement", Caissier, T0, "c"),
            s.Consommer(65_000m, "Vente", "KDM-VTE-2027-000001", "Achat ciment", Caissier, T0, "c"),
        };

        Assert.Equal(35_000m, s.Solde);
        Assert.Equal(s.Solde, mouvements.Sum(m => m.Montant));
        Assert.Equal([20_000m, 50_000m, 100_000m, 35_000m], mouvements.Select(m => m.SoldeApres));
        Assert.Equal(-65_000m, mouvements[^1].Montant);
        Assert.Equal(TypeMouvementProvision.Consommation, mouvements[^1].Type);
    }

    [Fact]
    public void Consommation_AuDelaDuSolde_Refusee_EtSoldeInchange_RM503()
    {
        var s = SoldeDe(35_000m);

        Assert.Equal("RM-503", Regle(() => s.Consommer(35_000.01m, "Vente", "V-2", "Achat", Caissier, T0, "c")));
        Assert.Equal(35_000m, s.Solde);
        s.Consommer(35_000m, "Vente", "V-2", "Achat", Caissier, T0, "c");
        Assert.Equal(0m, s.Solde);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-100)]
    public void Montant_NulOuNegatif_Refuse_LeSensVientDuType(decimal montant)
        => Assert.Equal("RM-502", Regle(() => SoldeDe(0m).Deposer(montant, null, "x", Caissier, T0, "c")));

    [Fact]
    public void Consommation_SansReferenceDeVente_Refusee()
        => Assert.Equal("RM-000", Regle(() => SoldeDe(1_000m).Consommer(10m, "Vente", " ", "x", Caissier, T0, "c")));

    [Fact]
    public void Mouvement_SansMotif_Refuse_RM001()
        => Assert.Equal("RM-001", Regle(() => SoldeDe(0m).Deposer(10m, null, " ", Caissier, T0, "c")));

    [Fact]
    public void Remboursement_SansDemandeValidee_Impossible_RM504()
    {
        var s = SoldeDe(10_000m);
        var demande = DemandeRemboursementProvision.Demander(Client, 5_000m, "Client déménage", SeuilPdg, Vendeur, T0);

        Assert.Equal("RM-504", Regle(() => s.Rembourser(demande, Financier, T0, "c")));
    }

    [Fact]
    public void Remboursement_ValideParUnAutre_ProduitUnMouvementLie()
    {
        var s = SoldeDe(10_000m);
        var demande = DemandeRemboursementProvision.Demander(Client, 4_000m, "Client déménage", SeuilPdg, Vendeur, T0);

        Assert.Equal("RM-007", Regle(() => demande.Valider(Vendeur, validateurEstPdg: true, T0)));
        demande.Valider(Financier, validateurEstPdg: false, T0);
        var m = s.Rembourser(demande, Financier, T0, "c");
        demande.Rattacher(m);

        Assert.Equal(6_000m, s.Solde);
        Assert.Equal(TypeMouvementProvision.Remboursement, m.Type);
        Assert.Equal(demande.Id.ToString(), m.DocumentReference);
        Assert.Equal(m.Id, demande.MouvementId);
        Assert.Equal("RM-504", Regle(() => demande.Valider(Pdg, true, T0)));
    }

    [Fact]
    public void Remboursement_AuDelaDuSeuil_SeulLePdgValide()
    {
        var demande = DemandeRemboursementProvision.Demander(Client, 50_000.01m, "Annulation chantier", SeuilPdg, Vendeur, T0);

        Assert.True(demande.ExigePdg);
        Assert.Equal("RM-504", Regle(() => demande.Valider(Financier, validateurEstPdg: false, T0)));
        demande.Valider(Pdg, validateurEstPdg: true, T0);
        Assert.Equal(StatutRemboursement.Validee, demande.Statut);
    }

    [Fact]
    public void Remboursement_AuSeuilExact_PasBesoinDuPdg()
        => Assert.False(DemandeRemboursementProvision.Demander(Client, SeuilPdg, "x", SeuilPdg, Vendeur, T0).ExigePdg);

    [Fact]
    public void Remboursement_PlusQueLeSoldeAuMomentDeLaValidation_Refuse_RM503()
    {
        var s = SoldeDe(10_000m);
        var demande = DemandeRemboursementProvision.Demander(Client, 8_000m, "Départ", SeuilPdg, Vendeur, T0);
        s.Consommer(5_000m, "Vente", "V-9", "Achat entre-temps", Caissier, T0, "c");
        demande.Valider(Financier, false, T0);

        Assert.Equal("RM-503", Regle(() => s.Rembourser(demande, Financier, T0, "c")));
        Assert.Equal(5_000m, s.Solde);
    }

    [Fact]
    public void Refus_ExigeUnMotif_EtClotLaDemande()
    {
        var demande = DemandeRemboursementProvision.Demander(Client, 1_000m, "x", SeuilPdg, Vendeur, T0);

        Assert.Equal("RM-000", Regle(() => demande.Refuser(Financier, "", T0)));
        demande.Refuser(Financier, "Provision liée à une commande en cours", T0);
        Assert.Equal(StatutRemboursement.Refusee, demande.Statut);
        Assert.Equal("RM-504", Regle(() => demande.Valider(Pdg, true, T0)));
    }
}
