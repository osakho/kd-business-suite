using KdBusiness.Payments.Domain;
using KdBusiness.SharedKernel;

namespace Payments.Domain.Tests;

public class EncaissementsTests
{
    private static readonly Guid Societe = Guid.CreateVersion7();
    private static readonly Guid Caissier = Guid.CreateVersion7();
    private static readonly DateTime T0 = new(2027, 1, 10, 8, 0, 0, DateTimeKind.Utc);

    private static Encaissement Mobile(decimal montant = 12_500m)
    {
        var e = Encaissement.Creer(Societe, "KDM-ENC-2027-000001", MoyenPaiement.Bankily, montant, Devise.MRU, "Vente", "KDM-VTE-1", "+222 44 00 00 00", Caissier, T0);
        e.AttacherReferenceExterne("SIM-BANKILY-1");
        return e;
    }

    private static string Regle(Action action) => Assert.Throws<RegleMetierException>(action).Regle;

    [Fact]
    public void Especes_ConfirmeesALaSaisie()
    {
        var e = Encaissement.Creer(Societe, "N1", MoyenPaiement.Especes, 5_000m, Devise.MRU, null, null, null, Caissier, T0);

        Assert.Equal(StatutEncaissement.Confirme, e.Statut);
        Assert.Equal(SourceConfirmation.Comptant, e.Source);
        Assert.Equal(T0, e.ConfirmeLeUtc);
    }

    [Fact]
    public void Mobile_EnAttenteTantQueLeFournisseurNAPasConfirme()
    {
        var e = Mobile();

        Assert.Equal(StatutEncaissement.EnAttente, e.Statut);
        Assert.Null(e.Source);
    }

    [Fact]
    public void Mobile_ConfirmeParLeCaissierCommeDesEspeces_Refuse_MenaceF6()
        => Assert.Equal("RM-307", Regle(() => Mobile().Confirmer(12_500m, SourceConfirmation.Comptant, T0)));

    [Fact]
    public void DoubleConfirmation_UnSeulEncaissement_RM307()
    {
        var e = Mobile();

        Assert.Equal(IssueConfirmation.Confirme, e.Confirmer(12_500m, SourceConfirmation.Webhook, T0));
        Assert.Equal(IssueConfirmation.DejaConfirme, e.Confirmer(12_500m, SourceConfirmation.Interrogation, T0.AddMinutes(1)));
        Assert.Equal(SourceConfirmation.Webhook, e.Source);
        Assert.Equal(T0, e.ConfirmeLeUtc);
    }

    [Fact]
    public void MontantRecuDifferent_Refuse_RM307()
    {
        var e = Mobile();

        Assert.Equal("RM-307", Regle(() => e.Confirmer(12_000m, SourceConfirmation.Webhook, T0)));
        Assert.Equal(StatutEncaissement.EnAttente, e.Statut);
    }

    [Fact]
    public void Echoue_NePeutPlusEtreConfirme()
    {
        var e = Mobile();
        e.Echouer("Solde insuffisant chez le client");

        Assert.Equal("RM-307", Regle(() => e.Confirmer(12_500m, SourceConfirmation.Webhook, T0)));
    }

    [Fact]
    public void Mobile_SansTelephone_Refuse_RM301()
        => Assert.Equal("RM-301", Regle(() => Encaissement.Creer(Societe, "N", MoyenPaiement.Masrvi, 10m, Devise.MRU, null, null, " ", Caissier, T0)));

    [Theory]
    [InlineData(0)]
    [InlineData(-5)]
    [InlineData(10.001)]
    public void Montant_InvalideRefuse_RM005(decimal montant)
        => Assert.Equal("RM-005", Regle(() => Encaissement.Creer(Societe, "N", MoyenPaiement.Especes, montant, Devise.MRU, null, null, null, Caissier, T0)));

    [Fact]
    public void ReferenceExterne_NeSAttacheQuUneFois()
        => Assert.Equal("RM-307", Regle(() => Mobile().AttacherReferenceExterne("SIM-AUTRE")));
}
