/**
 * Codes de permission « ressource.action » — miroir de KdBusiness.Contracts.Identity.CodesPermission (backend).
 * Le frontend ne fait que MASQUER : la vraie sécurité est côté API (policy par endpoint + filtre société + RLS).
 */
export const Permissions = {
  organisationLire: 'organisation.lire',
  organisationModifier: 'organisation.modifier',
  parametresLire: 'parametres.lire',
  auditLire: 'audit.lire',
  ventesLire: 'ventes.lire',
  ventesCreer: 'ventes.creer',
  stocksLire: 'stocks.lire',
  caisseCloturer: 'caisse.cloturer',
  validationsDecider: 'validations.decider',
  tableauBordPdgLire: 'tableau-bord-pdg.lire',
} as const;

export type CodePermission = (typeof Permissions)[keyof typeof Permissions];
