import { CleTraduction } from '../core/i18n/dictionnaires';
import { Permissions } from '../core/auth/permissions';

export interface EntreeMenu {
  libelle: CleTraduction;
  chemin: string;
  permission: string;
  /** Écran pas encore construit : affiché « à venir », sans lien. */
  aVenir?: boolean;
}

/** Une entrée n'apparaît que si l'utilisateur a la permission. */
export const MENU: EntreeMenu[] = [
  { libelle: 'menu.tableauBord', chemin: '/tableau-bord', permission: Permissions.organisationLire },
  { libelle: 'menu.articles', chemin: '/articles', permission: Permissions.catalogueLire },
  { libelle: 'menu.stocks', chemin: '/stocks', permission: Permissions.stocksLire },
  { libelle: 'menu.achats', chemin: '/achats', permission: Permissions.achatsLire },
  { libelle: 'menu.clients', chemin: '/clients', permission: Permissions.clientsLire },
  { libelle: 'menu.organisation', chemin: '/organisation', permission: Permissions.organisationLire },
  { libelle: 'menu.ventes', chemin: '/ventes', permission: Permissions.ventesCreer, aVenir: true },
  { libelle: 'menu.caisse', chemin: '/caisse', permission: Permissions.caisseCloturer, aVenir: true },
  { libelle: 'menu.validations', chemin: '/validations', permission: Permissions.validationsDecider, aVenir: true },
  { libelle: 'menu.audit', chemin: '/audit', permission: Permissions.auditLire, aVenir: true },
];

export function menuPour(aLaPermission: (code: string) => boolean): EntreeMenu[] {
  return MENU.filter((e) => aLaPermission(e.permission));
}
