using KdBusiness.Configuration.Domain;
using KdBusiness.SharedKernel;

namespace Configuration.Domain.Tests;

public class FormatNumeroTests
{
    [Fact]
    public void FormatParDefaut_D8_DonneKDM_FAC_2027_000123()
    {
        var format = new FormatNumero(ParametresParDefaut.Tous[ParametresParDefaut.CleFormatNumero].Valeur);
        Assert.Equal("KDM-FAC-2027-000123", format.Formater("KDM", "FAC", 2027, 123));
    }

    [Fact]
    public void FormatSansJetonNumero_EstRefuse_RM901()
        => Assert.Equal("RM-901", Assert.Throws<RegleMetierException>(() => new FormatNumero("{SOCIETE}-{TYPE}")).Regle);

    [Fact]
    public void ModifierParametre_SansMotif_EstRefuse()
    {
        var p = new Parametre(Guid.NewGuid(), "credit.echeance.jours", "30");
        Assert.Throws<RegleMetierException>(() => p.Modifier("45", null));
        p.Modifier("45", "Décision PDG du 19/12");
        Assert.Equal("45", p.Valeur);
    }
}
