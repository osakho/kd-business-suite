/**
 * Codes de permission « ressource.action » — miroir de KdBusiness.Contracts.Identity.CodesPermission (backend).
 * Le frontend ne fait que MASQUER : la vraie sécurité est côté API (policy par endpoint + filtre société + RLS).
 */
export const Permissions = {
  organisationLire: 'organisation.lire',
  organisationModifier: 'organisation.modifier',
  parametresLire: 'parametres.lire',
  auditLire: 'audit.lire',
  auditVerifier: 'audit.verifier',
  ventesLire: 'ventes.lire',
  ventesCreer: 'ventes.creer',
  catalogueLire: 'catalogue.lire',
  stocksLire: 'stocks.lire',
  stocksMouvementer: 'stocks.mouvementer',
  achatsLire: 'achats.lire',
  commandesValider: 'commandes.valider',
  fournisseursValider: 'fournisseurs.valider',
  caisseCloturer: 'caisse.cloturer',
  clientsLire: 'clients.lire',
  clientsGerer: 'clients.gerer',
  clientsValiderPlafond: 'clients.valider-plafond',
  creditDebloquer: 'credit.debloquer',
  provisionsLire: 'provisions.lire',
  provisionsDeposer: 'provisions.deposer',
  provisionsDemanderRemboursement: 'provisions.demander-remboursement',
  provisionsValiderRemboursement: 'provisions.valider-remboursement',
  provisionsValiderRemboursementMajeur: 'provisions.valider-remboursement-majeur',
  validationsDecider: 'validations.decider',
  tableauBordPdgLire: 'tableau-bord-pdg.lire',
} as const;

export type CodePermission = (typeof Permissions)[keyof typeof Permissions];
