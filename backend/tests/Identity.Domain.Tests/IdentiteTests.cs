using KdBusiness.Contracts.Identity;
using KdBusiness.Identity.Application;
using KdBusiness.Identity.Domain;
using KdBusiness.SharedKernel;

namespace Identity.Domain.Tests;

public class IdentiteTests
{
    private static readonly Guid Kdm = Guid.NewGuid();

    [Fact]
    public void RoleTechnique_NePeutPasRecevoirDePermissionFinanciere_RM008()
    {
        var adm = new Role("ADM", "Administrateur technique", estTechnique: true, exigeMfa: true);
        var ex = Assert.Throws<RegleMetierException>(() => adm.Accorder(Catalogue.Trouver(CodesPermission.VentesAnnuler)));
        Assert.Equal("RM-008", ex.Regle);
    }

    [Fact]
    public void Catalogue_RoleAdm_NAAucunePermissionFinanciere()
    {
        var adm = Catalogue.RolesParDefaut().Single(r => r.Code == "ADM");
        Assert.True(adm.EstTechnique);
        Assert.DoesNotContain(adm.Permissions, p => p.EstFinanciere);
    }

    [Fact]
    public void Catalogue_TousLesRolesFinanciers_ExigentLeMfa_RM703()
        => Assert.All(Catalogue.RolesParDefaut().Where(r => r.EstFinancier), r => Assert.True(r.ExigeMfa));

    [Fact]
    public void Catalogue_CodesPublies_SontTousCatalogues()
    {
        var publies = typeof(CodesPermission).GetFields().Select(f => (string)f.GetValue(null)!);
        Assert.All(publies, c => Assert.Contains(Catalogue.Permissions, p => p.Code == c));
    }

    [Fact]
    public void Permission_FormatRessourceAction()
    {
        var p = new Permission("ventes.annuler", true);
        Assert.Equal("ventes", p.Ressource);
        Assert.Equal("annuler", p.Action);
        Assert.Throws<RegleMetierException>(() => new Permission("ventes", false));
    }

    [Fact]
    public void AttributionRoleFinancier_AttendLaValidationDuPdg()
    {
        var caissier = Catalogue.RolesParDefaut().Single(r => r.Code == "CAIS");
        var admin = Guid.NewGuid();
        var affectation = Affectation.Creer(Guid.NewGuid(), caissier, Kdm, admin, []);
        Assert.Equal(StatutAffectation.EnAttenteValidationPdg, affectation.Statut);

        Assert.Throws<RegleMetierException>(() => affectation.ValiderParPdg(Guid.NewGuid(), estPdg: false));
        affectation.ValiderParPdg(Guid.NewGuid(), estPdg: true);
        Assert.Equal(StatutAffectation.Active, affectation.Statut);
    }

    [Fact]
    public void AttributionRoleNonFinancier_EstActiveDirectement()
    {
        var mag = Catalogue.RolesParDefaut().Single(r => r.Code == "MAG");
        Assert.Equal(StatutAffectation.Active, Affectation.Creer(Guid.NewGuid(), mag, Kdm, Guid.NewGuid(), []).Statut);
    }

    [Fact]
    public void AdministrateurTechnique_NePeutPasRecevoirUnRoleFinancier_RM008()
    {
        var roles = Catalogue.RolesParDefaut();
        var ex = Assert.Throws<RegleMetierException>(() =>
            Affectation.Creer(Guid.NewGuid(), roles.Single(r => r.Code == "FIN"), Kdm, Guid.NewGuid(), [roles.Single(r => r.Code == "ADM")]));
        Assert.Equal("RM-008", ex.Regle);
    }

    [Fact]
    public void SAttribuerUnRole_EstInterdit_RM007()
    {
        var moi = Guid.NewGuid();
        var ex = Assert.Throws<RegleMetierException>(() => Affectation.Creer(moi, Catalogue.RolesParDefaut().Single(r => r.Code == "MAG"), Kdm, moi, []));
        Assert.Equal("RM-007", ex.Regle);
    }
}
