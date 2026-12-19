import { CleTraduction } from '../core/i18n/dictionnaires';
import { Permissions } from '../core/auth/permissions';

export interface EntreeMenu {
  libelle: CleTraduction;
  chemin: string;
  permission: string;
}

/** Une entrée n'apparaît que si l'utilisateur a la permission (les écrans phase 3+ sont déjà déclarés). */
export const MENU: EntreeMenu[] = [
  { libelle: 'menu.tableauBord', chemin: '/tableau-bord', permission: Permissions.organisationLire },
  { libelle: 'menu.ventes', chemin: '/ventes', permission: Permissions.ventesCreer },
  { libelle: 'menu.stocks', chemin: '/stocks', permission: Permissions.stocksLire },
  { libelle: 'menu.caisse', chemin: '/caisse', permission: Permissions.caisseCloturer },
  { libelle: 'menu.validations', chemin: '/validations', permission: Permissions.validationsDecider },
  { libelle: 'menu.organisation', chemin: '/organisation', permission: Permissions.organisationLire },
  { libelle: 'menu.audit', chemin: '/audit', permission: Permissions.auditLire },
];

export function menuPour(aLaPermission: (code: string) => boolean): EntreeMenu[] {
  return MENU.filter((e) => aLaPermission(e.permission));
}
