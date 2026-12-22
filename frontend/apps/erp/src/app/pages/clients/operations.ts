import { Permissions } from '../../core/auth/permissions';

export type Operation = 'depot' | 'remboursement' | 'plafond' | 'blocage' | 'deblocage';

/** Opérations proposées sur une fiche client. L'API revérifie la permission et la séparation des tâches. */
export function operationsPour(aLaPermission: (code: string) => boolean, bloque: boolean): Operation[] {
  const toutes: [Operation, string, boolean][] = [
    ['depot', Permissions.provisionsDeposer, true],
    ['remboursement', Permissions.provisionsDemanderRemboursement, true],
    ['plafond', Permissions.clientsGerer, true],
    ['blocage', Permissions.clientsGerer, !bloque],
    ['deblocage', Permissions.creditDebloquer, bloque],
  ];
  return toutes.filter(([, permission, possible]) => possible && aLaPermission(permission)).map(([operation]) => operation);
}

export const REQUETES: Record<Operation, { chemin: string; methode: 'POST' | 'PUT'; montant: boolean }> = {
  depot: { chemin: 'provision/depots', methode: 'POST', montant: true },
  remboursement: { chemin: 'provision/remboursements', methode: 'POST', montant: true },
  plafond: { chemin: 'plafond', methode: 'PUT', montant: true },
  blocage: { chemin: 'blocage', methode: 'POST', montant: false },
  deblocage: { chemin: 'deblocage', methode: 'POST', montant: false },
};
