using KdBusiness.Sales.Domain;
using KdBusiness.SharedKernel;

namespace Sales.Domain.Tests;

public class ClientsTests
{
    private static readonly Guid Societe = Guid.CreateVersion7();
    private static readonly DateTime T0 = new(2027, 1, 10, 8, 0, 0, DateTimeKind.Utc);
    private static readonly Guid Vendeur = Guid.CreateVersion7();
    private static readonly Guid Financier = Guid.CreateVersion7();
    private static readonly Guid Pdg = Guid.CreateVersion7();

    private static Client ClientAvecPlafond(decimal plafond)
    {
        var c = Client.Creer(Societe, "c-001", "Quincaillerie du Ksar", TypeClient.Revendeur, Devise.MRU, Vendeur, T0, plafondDemande: plafond);
        if (plafond > 0m)
        {
            c.ValiderPlafond(Financier);
        }

        return c;
    }

    private static string Regle(Action action) => Assert.Throws<RegleMetierException>(action).Regle;

    [Fact]
    public void Creation_LePlafondDemandeNEstPasEnVigueurAvantValidation()
    {
        var c = Client.Creer(Societe, "c-001", "Ksar", TypeClient.Pro, Devise.MRU, Vendeur, T0, plafondDemande: 200_000m);

        Assert.Equal("C-001", c.Code);
        Assert.Equal(0m, c.PlafondCredit);
        Assert.Equal(200_000m, c.PlafondPropose);
    }

    [Fact]
    public void HaussePlafond_ValideeParUneAutrePersonne_RM007()
    {
        var c = ClientAvecPlafond(100_000m);
        c.ModifierPlafond(300_000m, Vendeur);

        Assert.Equal(100_000m, c.PlafondCredit);
        Assert.Equal("RM-007", Regle(() => c.ValiderPlafond(Vendeur)));

        c.ValiderPlafond(Financier);
        Assert.Equal(300_000m, c.PlafondCredit);
        Assert.Null(c.PlafondPropose);
        Assert.Equal(Financier, c.PlafondValideParId);
    }

    [Fact]
    public void BaissePlafond_EffetImmediat_EtAnnuleLaHausseEnAttente()
    {
        var c = ClientAvecPlafond(100_000m);
        c.ModifierPlafond(500_000m, Vendeur);
        c.ModifierPlafond(40_000m, Vendeur);

        Assert.Equal(40_000m, c.PlafondCredit);
        Assert.Null(c.PlafondPropose);
        Assert.Equal("RM-501", Regle(() => c.ValiderPlafond(Financier)));
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(10.555)]
    public void Plafond_NegatifOuTropDeDecimales_Refuse_RM005(decimal plafond)
        => Assert.Equal("RM-005", Regle(() => ClientAvecPlafond(0m).ModifierPlafond(plafond, Vendeur)));

    [Fact]
    public void Credit_DansLePlafond_Accorde()
    {
        var controle = RegleCredit.Controler(ClientAvecPlafond(100_000m), encours: 60_000m, montant: 40_000m, T0);

        Assert.Equal(DecisionCredit.Accorde, controle.Decision);
        Assert.Equal(40_000m, controle.Disponible);
    }

    [Fact]
    public void Credit_PlafondDepasse_Refuse_RM501()
    {
        var controle = RegleCredit.Controler(ClientAvecPlafond(100_000m), encours: 60_000m, montant: 40_000.01m, T0);

        Assert.Equal(DecisionCredit.RefusePlafondDepasse, controle.Decision);
        Assert.False(controle.Accorde);
    }

    [Fact]
    public void Credit_ClientBloque_RefuseMemeDansLePlafond_RM501()
    {
        var c = ClientAvecPlafond(100_000m);
        c.Bloquer("Chèque impayé", Financier, T0);

        Assert.Equal(DecisionCredit.RefuseClientBloque, RegleCredit.Controler(c, 0m, 1_000m, T0).Decision);
    }

    [Fact]
    public void Deblocage_ParCeluiQuiABloque_Refuse_RM007()
    {
        var c = ClientAvecPlafond(100_000m);
        c.Bloquer("Retard de paiement", Pdg, T0);

        Assert.Equal("RM-007", Regle(() => c.Debloquer(Pdg)));
        c.Debloquer(Guid.CreateVersion7());
        Assert.False(c.Bloque);
        Assert.Null(c.MotifBlocage);
    }

    [Fact]
    public void Blocage_SansMotif_Refuse()
        => Assert.Equal("RM-000", Regle(() => ClientAvecPlafond(0m).Bloquer(" ", Financier, T0)));

    [Fact]
    public void Derogation_AccordeeParLePdg_PermetLeCreditHorsPlafond_UneSeuleFois()
    {
        var c = ClientAvecPlafond(100_000m);
        c.Bloquer("Retard", Financier, T0);
        var d = DerogationCredit.Demander(c, 150_000m, "Chantier mosquée, paiement à 15 jours", Vendeur, T0);

        Assert.Equal("RM-007", Regle(() => d.Accorder(Vendeur, T0, TimeSpan.FromHours(24))));
        d.Accorder(Pdg, T0, TimeSpan.FromHours(24));

        var controle = RegleCredit.Controler(c, 90_000m, 150_000m, T0.AddHours(1), d);
        Assert.Equal(DecisionCredit.AccordeParDerogation, controle.Decision);
        Assert.Equal(d.Id, controle.DerogationId);

        d.Utiliser(150_000m, "KDM-VTE-2027-000001", T0.AddHours(1));
        Assert.Equal("RM-501", Regle(() => d.Utiliser(150_000m, "KDM-VTE-2027-000002", T0.AddHours(1))));
        Assert.Equal(DecisionCredit.RefuseClientBloque, RegleCredit.Controler(c, 90_000m, 150_000m, T0.AddHours(1), d).Decision);
    }

    [Fact]
    public void Derogation_Expiree_OuMontantSuperieur_NeCouvrePas()
    {
        var c = ClientAvecPlafond(0m);
        var d = DerogationCredit.Demander(c, 50_000m, "Client fidèle", Vendeur, T0);
        d.Accorder(Pdg, T0, TimeSpan.FromHours(24));

        Assert.Equal(DecisionCredit.RefusePlafondDepasse, RegleCredit.Controler(c, 0m, 50_000.01m, T0, d).Decision);
        Assert.Equal(DecisionCredit.RefusePlafondDepasse, RegleCredit.Controler(c, 0m, 10_000m, T0.AddHours(24), d).Decision);
    }

    [Fact]
    public void Derogation_Refusee_NeCouvrePas_EtNeSeDecidePasDeuxFois()
    {
        var c = ClientAvecPlafond(0m);
        var d = DerogationCredit.Demander(c, 50_000m, "Client fidèle", Vendeur, T0);
        d.Refuser(Pdg, T0);

        Assert.False(d.Couvre(1m, T0));
        Assert.Equal("RM-501", Regle(() => d.Accorder(Pdg, T0, TimeSpan.FromHours(1))));
    }

    [Fact]
    public void Derogation_DUnAutreClient_Ignoree()
    {
        var c = ClientAvecPlafond(0m);
        var autre = ClientAvecPlafond(0m);
        var d = DerogationCredit.Demander(autre, 50_000m, "x", Vendeur, T0);
        d.Accorder(Pdg, T0, TimeSpan.FromHours(1));

        Assert.Equal(DecisionCredit.RefusePlafondDepasse, RegleCredit.Controler(c, 0m, 10m, T0, d).Decision);
    }
}
