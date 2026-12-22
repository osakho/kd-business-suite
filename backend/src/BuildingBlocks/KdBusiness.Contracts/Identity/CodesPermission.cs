namespace KdBusiness.Contracts.Identity;

/// <summary>
/// Codes de permission « ressource.action » publiés pour que chaque module protège ses endpoints sans dépendre
/// du module Identité. Le catalogue complet (financière ou non) est dans Identity.Application.
/// </summary>
public static class CodesPermission
{
    public const string OrganisationLire = "organisation.lire";
    public const string OrganisationModifier = "organisation.modifier";
    public const string ParametresLire = "parametres.lire";
    public const string ParametresValider = "parametres.valider";
    public const string AuditLire = "audit.lire";
    /// <summary>Motifs et valeurs avant/après du journal, qui portent des montants : jamais pour l'administrateur technique (RM-008).</summary>
    public const string AuditLireValeurs = "audit.lire-valeurs";
    public const string AuditVerifier = "audit.verifier";
    public const string UtilisateursGerer = "utilisateurs.gerer";
    public const string ParametresTechniquesGerer = "parametres-techniques.gerer";
    public const string VentesLire = "ventes.lire";
    public const string VentesCreer = "ventes.creer";
    public const string VentesAnnuler = "ventes.annuler";
    public const string RemisesValider = "remises.valider";
    public const string CaisseCloturer = "caisse.cloturer";
    public const string CaisseValiderCloture = "caisse.valider-cloture";
    public const string CatalogueLire = "catalogue.lire";
    public const string CatalogueModifier = "catalogue.modifier";
    public const string PrixModifier = "prix.modifier";
    public const string StocksLire = "stocks.lire";
    public const string StocksMouvementer = "stocks.mouvementer";
    public const string StocksContrepasser = "stocks.contrepasser";
    public const string AchatsLire = "achats.lire";
    public const string FournisseursGerer = "fournisseurs.gerer";
    public const string FournisseursValider = "fournisseurs.valider";
    public const string CommandesCreer = "commandes.creer";
    public const string CommandesValider = "commandes.valider";
    public const string ReceptionsEnregistrer = "receptions.enregistrer";
    public const string FacturesFournisseursSaisir = "factures-fournisseurs.saisir";
    public const string PaiementsFournisseursValider = "paiements-fournisseurs.valider";
    public const string ClientsLire = "clients.lire";
    public const string ClientsGerer = "clients.gerer";
    public const string ClientsValiderPlafond = "clients.valider-plafond";

    /// <summary>RM-501 : déblocage d'un client et dérogations de crédit hors plafond. PDG seulement.</summary>
    public const string CreditDebloquer = "credit.debloquer";
    public const string ProvisionsLire = "provisions.lire";
    public const string ProvisionsDeposer = "provisions.deposer";
    public const string ProvisionsConsommer = "provisions.consommer";
    public const string ProvisionsDemanderRemboursement = "provisions.demander-remboursement";
    public const string ProvisionsValiderRemboursement = "provisions.valider-remboursement";

    /// <summary>RM-504 : validation d'un remboursement au-delà du seuil (50 000 MRU par défaut). PDG seulement.</summary>
    public const string ProvisionsValiderRemboursementMajeur = "provisions.valider-remboursement-majeur";
    public const string PaiementsLire = "paiements.lire";
    public const string PaiementsEncaisser = "paiements.encaisser";

    /// <summary>Simulateur de paiement mobile (RM-010) : n'existe que si « Paiements:Simulation:Actif » ; donnée à aucun rôle.</summary>
    public const string PaiementsSimuler = "paiements.simuler";
    public const string ComptabiliteEcrire = "comptabilite.ecrire";
    public const string ValidationsDecider = "validations.decider";
    public const string ReglesValidationModifier = "regles-validation.modifier";
    public const string TableauBordPdgLire = "tableau-bord-pdg.lire";
}
