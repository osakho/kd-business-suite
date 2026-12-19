using KdBusiness.Organization.Domain;
using KdBusiness.SharedKernel;

namespace Organization.Domain.Tests;

public class OrganisationTests
{
    private static Societe Kdm() => Societe.Creer(IdentifiantsReference.KdMarket, IdentifiantsReference.GroupeKd, "kdm", "KD MARKET");

    [Fact]
    public void CreerSociete_NormaliseLeCode_EtLeveSocieteCreee()
    {
        var societe = Kdm();
        Assert.Equal("KDM", societe.Code);
        Assert.Equal("MRU", societe.DeviseParDefaut);
        Assert.Equal(HeureMetier.FuseauNouakchott, societe.Fuseau);
        Assert.IsType<SocieteCreee>(Assert.Single(societe.Evenements));
    }

    [Theory]
    [InlineData("K")]
    [InlineData("KD-M")]
    [InlineData("KDMARKET")]
    public void CreerSociete_CodeInvalide_EstRefuse(string code)
        => Assert.Throws<RegleMetierException>(() => Societe.Creer(Guid.NewGuid(), Guid.NewGuid(), code, "X"));

    [Fact]
    public void Site_HeriteDeLaSociete()
    {
        var site = Site.Creer(Kdm(), TypeSite.Magasin, "Magasin principal");
        Assert.Equal(IdentifiantsReference.KdMarket, site.SocieteId);
    }

    [Fact]
    public void Caisse_SurUnDepot_EstRefusee()
    {
        var depot = Site.Creer(Kdm(), TypeSite.Depot, "Dépôt");
        Assert.Throws<RegleMetierException>(() => Caisse.Creer(depot, "C1"));
    }

    [Fact]
    public void Site_DansSocieteInactive_EstRefuse()
    {
        var societe = Kdm();
        societe.Desactiver();
        Assert.Throws<RegleMetierException>(() => Site.Creer(societe, TypeSite.Magasin, "M"));
    }
}
