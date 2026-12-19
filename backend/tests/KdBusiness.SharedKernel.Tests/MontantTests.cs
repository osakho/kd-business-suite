using KdBusiness.SharedKernel;

namespace KdBusiness.SharedKernel.Tests;

public class MontantTests
{
    [Fact]
    public void Addition_MemeDevise_AdditionneLesValeurs()
        => Assert.Equal(Montant.Mru(150.25m), Montant.Mru(100m) + Montant.Mru(50.25m));

    [Fact]
    public void Addition_DevisesDifferentes_EstRefusee_RM005()
    {
        var ex = Assert.Throws<RegleMetierException>(() => Montant.Mru(100m) + new Montant(1m, Devise.EUR));
        Assert.Equal("RM-005", ex.Regle);
    }

    [Theory]
    [InlineData(10.125, 10.13)]
    [InlineData(10.124, 10.12)]
    [InlineData(-10.125, -10.13)]
    public void Arrondir_EstExplicite_EtCommercial(decimal valeur, decimal attendu)
        => Assert.Equal(attendu, Montant.Mru(valeur).Arrondir().Valeur);

    [Fact]
    public void ExempleProvision_RM502_20000_30000_50000_moins_65000_donne_35000()
    {
        var solde = Montant.Mru(20_000m) + Montant.Mru(30_000m) + Montant.Mru(50_000m) - Montant.Mru(65_000m);
        Assert.Equal(Montant.Mru(35_000m), solde);
    }

    [Fact]
    public void Devise_Invalide_EstRefusee()
        => Assert.Throws<RegleMetierException>(() => new Devise("mru"));

    [Fact]
    public void Conversion_ExigeUnTauxPositif()
    {
        Assert.Throws<RegleMetierException>(() => Montant.Mru(10m).Convertir(Devise.EUR, 0m));
        Assert.Equal(new Montant(25m, Devise.EUR), Montant.Mru(1000m).Convertir(Devise.EUR, 0.025m));
    }
}
