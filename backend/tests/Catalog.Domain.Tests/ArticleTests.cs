using KdBusiness.Catalog.Domain;
using KdBusiness.SharedKernel;

namespace Catalog.Domain.Tests;

public class ArticleTests
{
    private static readonly Guid Societe = Guid.CreateVersion7();
    private static readonly DateTime T0 = new(2027, 1, 10, 8, 0, 0, DateTimeKind.Utc);

    private static Article FerDouze()
    {
        var article = Article.Creer(Societe, "fer-12", "Fer à béton Ø12", "kg");
        article.DefinirConversion("BAR", 10.66m);
        article.DefinirConversion("T", 1000m);
        return article;
    }

    [Fact]
    public void Creer_NormaliseSkuEtUnite_EtLeveUnEvenement()
    {
        var article = FerDouze();
        Assert.Equal("FER-12", article.Sku);
        Assert.Equal("KG", article.UniteBase);
        Assert.Equal(StatutArticle.Actif, article.Statut);
        Assert.IsType<ArticleCree>(Assert.Single(article.Evenements));
    }

    [Theory]
    [InlineData(3, "BAR", 31.98)]
    [InlineData(2, "T", 2000)]
    [InlineData(5, "KG", 5)]
    [InlineData(5, null, 5)]
    public void VersUniteBase_ConvertitSelonLaTable_RM105(decimal quantite, string? unite, decimal attendu)
        => Assert.Equal(attendu, FerDouze().VersUniteBase(quantite, unite));

    [Fact]
    public void VersUniteBase_UniteSansConversion_EstRefusee_RM105()
    {
        var ex = Assert.Throws<RegleMetierException>(() => FerDouze().VersUniteBase(1m, "SAC"));
        Assert.Equal("RM-105", ex.Regle);
    }

    [Theory]
    [InlineData("KG", 2)]
    [InlineData("BAR", 0)]
    [InlineData("BAR", -1)]
    [InlineData("BAR", 0.0000001)]
    public void DefinirConversion_Invalide_EstRefusee_RM105(string unite, decimal facteur)
        => Assert.Equal("RM-105", Assert.Throws<RegleMetierException>(() => FerDouze().DefinirConversion(unite, facteur)).Regle);

    [Fact]
    public void DefinirConversion_Existante_EstRemplacee()
    {
        var article = FerDouze();
        article.DefinirConversion("BAR", 10.5m);
        Assert.Equal(10.5m, Assert.Single(article.Conversions, c => c.Unite == "BAR").FacteurVersBase);
    }

    [Fact]
    public void DefinirPrix_ClotureLePrecedent_EtGardeLHistorique()
    {
        var article = FerDouze();
        article.DefinirPrix(TypePrix.VenteDetail, Montant.Mru(45m), T0, Guid.NewGuid(), "Prix initial");
        article.DefinirPrix(TypePrix.VenteDetail, Montant.Mru(48m), T0.AddDays(30), Guid.NewGuid(), "Hausse fournisseur");

        Assert.Equal(2, article.Prix.Count);
        Assert.Equal(45m, article.PrixA(TypePrix.VenteDetail, T0.AddDays(29))!.Valeur);
        Assert.Equal(48m, article.PrixA(TypePrix.VenteDetail, T0.AddDays(30))!.Valeur);
        Assert.Null(article.PrixA(TypePrix.VenteDetail, T0.AddSeconds(-1)));
        var ancien = article.Prix.Single(p => p.Valeur == 45m);
        Assert.Equal(T0.AddDays(30), ancien.FinUtc);
        Assert.Single(article.Prix, p => p.FinUtc is null);
    }

    [Fact]
    public void DefinirPrix_TypesIndependants()
    {
        var article = FerDouze();
        article.DefinirPrix(TypePrix.VenteDetail, Montant.Mru(45m), T0, null, "Détail");
        article.DefinirPrix(TypePrix.VenteGros, Montant.Mru(42m), T0, null, "Gros");
        Assert.Equal(42m, article.PrixA(TypePrix.VenteGros, T0)!.Valeur);
        Assert.Equal(45m, article.PrixA(TypePrix.VenteDetail, T0)!.Valeur);
    }

    [Fact]
    public void DefinirPrix_SansMotif_EstRefuse_RM001()
        => Assert.Equal("RM-001", Assert.Throws<RegleMetierException>(() => FerDouze().DefinirPrix(TypePrix.VenteDetail, Montant.Mru(45m), T0, null, " ")).Regle);

    [Fact]
    public void DefinirPrix_AvantLePrixEnVigueur_EstRefuse_PasDeReecritureDeLHistorique()
    {
        var article = FerDouze();
        article.DefinirPrix(TypePrix.VenteDetail, Montant.Mru(45m), T0, null, "Prix initial");
        Assert.Equal("RM-001", Assert.Throws<RegleMetierException>(() => article.DefinirPrix(TypePrix.VenteDetail, Montant.Mru(40m), T0.AddDays(-1), null, "Rétroactif")).Regle);
    }

    [Fact]
    public void DefinirPrix_Negatif_OuAutreDevise_EstRefuse_RM005()
    {
        var article = FerDouze();
        Assert.Equal("RM-005", Assert.Throws<RegleMetierException>(() => article.DefinirPrix(TypePrix.VenteDetail, Montant.Mru(-1m), T0, null, "Erreur")).Regle);
        article.DefinirPrix(TypePrix.VenteDetail, Montant.Mru(45m), T0, null, "Prix initial");
        Assert.Equal("RM-005", Assert.Throws<RegleMetierException>(() => article.DefinirPrix(TypePrix.VenteDetail, new Montant(1m, Devise.EUR), T0.AddDays(1), null, "Devise")).Regle);
    }

    [Fact]
    public void Archiver_EstDefinitif_RM002()
    {
        var article = FerDouze();
        article.Archiver();
        Assert.Throws<RegleMetierException>(article.Reactiver);
        Assert.Throws<RegleMetierException>(() => article.DefinirPrix(TypePrix.VenteDetail, Montant.Mru(1m), T0, null, "Après archivage"));
    }

    [Fact]
    public void DefinirSeuils_CritiqueAuDessusDeLAlerte_EstRefuse_RM107()
        => Assert.Equal("RM-107", Assert.Throws<RegleMetierException>(() => FerDouze().DefinirSeuils(10m, 20m)).Regle);
}
