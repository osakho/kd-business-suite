using KdBusiness.Identity.Domain;
using P = KdBusiness.Contracts.Identity.CodesPermission;

namespace KdBusiness.Identity.Application;

/// <summary>
/// Catalogue versionné des permissions et des rôles par défaut (extrait de docs/securite/matrice-roles.md).
/// Phase 2 : sous-ensemble couvrant les modules livrés ; complété module par module.
/// </summary>
public static class Catalogue
{
    public static IReadOnlyList<Permission> Permissions { get; } =
    [
        new(P.OrganisationLire, false),
        new(P.OrganisationModifier, false),
        new(P.ParametresLire, false),
        new(P.ParametresValider, true),
        new(P.AuditLire, false),
        new(P.AuditLireValeurs, true),
        new(P.AuditVerifier, false),
        new(P.UtilisateursGerer, false),
        new(P.ParametresTechniquesGerer, false),
        new(P.VentesLire, true),
        new(P.VentesCreer, true),
        new(P.VentesAnnuler, true),
        new(P.RemisesValider, true),
        new(P.CaisseCloturer, true),
        new(P.CaisseValiderCloture, true),
        new(P.CatalogueLire, false),
        new(P.CatalogueModifier, false),
        new(P.PrixModifier, true),
        new(P.StocksLire, false),
        new(P.StocksMouvementer, false),
        new(P.StocksContrepasser, false),
        new(P.AchatsLire, true),
        new(P.FournisseursGerer, true),
        new(P.FournisseursValider, true),
        new(P.CommandesCreer, true),
        new(P.CommandesValider, true),
        new(P.ReceptionsEnregistrer, false),
        new(P.FacturesFournisseursSaisir, true),
        new(P.PaiementsFournisseursValider, true),
        new(P.ClientsLire, true),
        new(P.ClientsGerer, true),
        new(P.ClientsValiderPlafond, true),
        new(P.CreditDebloquer, true),
        new(P.ProvisionsLire, true),
        new(P.ProvisionsDeposer, true),
        new(P.ProvisionsConsommer, true),
        new(P.ProvisionsDemanderRemboursement, true),
        new(P.ProvisionsValiderRemboursement, true),
        new(P.ProvisionsValiderRemboursementMajeur, true),
        new(P.PaiementsLire, true),
        new(P.PaiementsEncaisser, true),
        new(P.PaiementsSimuler, true),
        new(P.ComptabiliteEcrire, true),
        new(P.ValidationsDecider, true),
        new(P.ReglesValidationModifier, true),
        new(P.TableauBordPdgLire, true),
    ];

    public static Permission Trouver(string code) => Permissions.Single(p => p.Code == code);

    public static IReadOnlyList<Role> RolesParDefaut()
    {
        Role Creer(string code, string libelle, bool technique, params string[] permissions)
        {
            var role = new Role(code, libelle, technique, exigeMfa: true);
            foreach (var p in permissions)
            {
                role.Accorder(Trouver(p));
            }

            return role;
        }

        return
        [
            Creer("PDG", "Président-directeur général", false, P.OrganisationLire, P.ParametresLire, P.ParametresValider, P.AuditLire, P.AuditLireValeurs, P.AuditVerifier,
                P.UtilisateursGerer, P.VentesLire, P.VentesAnnuler, P.RemisesValider, P.CaisseValiderCloture, P.StocksLire,
                P.CatalogueLire, P.PrixModifier, P.StocksContrepasser, P.AchatsLire, P.CommandesValider, P.FournisseursValider, P.PaiementsFournisseursValider, P.ValidationsDecider, P.ReglesValidationModifier, P.TableauBordPdgLire,
                P.ClientsLire, P.ClientsValiderPlafond, P.CreditDebloquer, P.ProvisionsLire, P.ProvisionsValiderRemboursement, P.ProvisionsValiderRemboursementMajeur, P.PaiementsLire),
            Creer("FIN", "Chef financier", false, P.OrganisationLire, P.ParametresLire, P.AuditLire, P.AuditLireValeurs, P.VentesLire, P.CaisseCloturer,
                P.CaisseValiderCloture, P.PaiementsFournisseursValider, P.ValidationsDecider, P.StocksLire, P.CatalogueLire, P.StocksContrepasser, P.AchatsLire, P.FournisseursValider,
                P.ClientsLire, P.ClientsGerer, P.ClientsValiderPlafond, P.ProvisionsLire, P.ProvisionsValiderRemboursement, P.PaiementsLire),
            Creer("VTE", "Responsable ventes", false, P.OrganisationLire, P.CatalogueLire, P.StocksLire, P.VentesLire, P.VentesCreer, P.ClientsLire, P.ClientsGerer,
                P.ProvisionsLire, P.ProvisionsDeposer, P.ProvisionsConsommer, P.ProvisionsDemanderRemboursement, P.PaiementsLire, P.PaiementsEncaisser),
            Creer("CAIS", "Caissier", false, P.OrganisationLire, P.CatalogueLire, P.VentesCreer, P.VentesLire, P.CaisseCloturer,
                P.ClientsLire, P.ProvisionsLire, P.ProvisionsDeposer, P.ProvisionsConsommer, P.PaiementsLire, P.PaiementsEncaisser),
            Creer("MAG", "Magasinier", false, P.OrganisationLire, P.CatalogueLire, P.CatalogueModifier, P.StocksLire, P.StocksMouvementer, P.ReceptionsEnregistrer),
            Creer("ACH", "Achats", false, P.OrganisationLire, P.CatalogueLire, P.StocksLire, P.AchatsLire, P.FournisseursGerer, P.CommandesCreer),
            Creer("CPT", "Comptable", false, P.OrganisationLire, P.CatalogueLire, P.AchatsLire, P.FacturesFournisseursSaisir),
            Creer("AUD", "Auditeur", false, P.OrganisationLire, P.ParametresLire, P.AuditLire, P.AuditLireValeurs, P.AuditVerifier, P.VentesLire, P.StocksLire, P.CatalogueLire),
            Creer("ADM", "Administrateur technique", true, P.OrganisationLire, P.OrganisationModifier, P.UtilisateursGerer, P.ParametresTechniquesGerer, P.AuditLire),
        ];
    }
}
