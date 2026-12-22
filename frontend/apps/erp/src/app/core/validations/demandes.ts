import { BonCommande, Client, DemandeRemboursement, Fournisseur } from '../api/modeles';
import { Permissions } from '../auth/permissions';

export type TypeDemande = 'remboursement' | 'plafond' | 'commande' | 'fournisseur';

/** Opération qui attend l'accord d'une deuxième personne (RM-007). */
export interface Demande {
  id: string;
  type: TypeDemande;
  titre: string;
  detail: string;
  montant: number | null;
  devise: string;
  demandeurId: string | null;
  /** Remboursement au-delà du seuil : réservé au PDG (RM-504). */
  reservePdg: boolean;
  lien: string;
}

export interface Sources {
  remboursements: DemandeRemboursement[];
  clients: Client[];
  bons: BonCommande[];
  fournisseurs: Fournisseur[];
}

export function regrouperDemandes({ remboursements, clients, bons, fournisseurs }: Sources): Demande[] {
  return [
    ...remboursements.filter((r) => r.statut === 'EnAttente').map((r): Demande => ({
      id: r.id, type: 'remboursement', titre: clients.find((c) => c.id === r.clientId)?.nom ?? '', detail: r.motif,
      montant: r.montant, devise: r.devise, demandeurId: r.demandeParId, reservePdg: r.exigePdg, lien: '/clients',
    })),
    ...clients.filter((c) => c.plafondPropose !== null).map((c): Demande => ({
      id: c.id, type: 'plafond', titre: c.nom, detail: '', montant: c.plafondPropose, devise: c.devise, demandeurId: c.plafondProposeParId, reservePdg: false, lien: '/clients',
    })),
    ...bons.filter((b) => b.statut === 'EnAttenteValidation').map((b): Demande => ({
      id: b.id, type: 'commande', titre: b.numero, detail: fournisseurs.find((x) => x.id === b.fournisseurId)?.raisonSociale ?? '',
      montant: b.total, devise: b.devise, demandeurId: b.creeParId, reservePdg: false, lien: '/achats',
    })),
    ...fournisseurs.filter((x) => x.statut === 'EnAttenteValidation').map((x): Demande => ({
      id: x.id, type: 'fournisseur', titre: x.raisonSociale, detail: x.code, montant: null, devise: '', demandeurId: x.creeParId, reservePdg: false, lien: '/achats',
    })),
  ];
}

const PERMISSION: Record<TypeDemande, string> = {
  remboursement: Permissions.provisionsValiderRemboursement,
  plafond: Permissions.clientsValiderPlafond,
  commande: Permissions.commandesValider,
  fournisseur: Permissions.fournisseursValider,
};

export type Obstacle = 'sienne' | 'reservePdg' | 'autreRole' | null;

/** Pourquoi l'utilisateur ne peut pas décider, ou null s'il le peut. L'API refait tous ces contrôles. */
export function obstacle(demande: Demande, utilisateurId: string, aLaPermission: (code: string) => boolean): Obstacle {
  if (demande.demandeurId === utilisateurId) return 'sienne';
  if (!aLaPermission(PERMISSION[demande.type])) return 'autreRole';
  if (demande.reservePdg && !aLaPermission(Permissions.provisionsValiderRemboursementMajeur)) return 'reservePdg';
  return null;
}

export interface RequeteDecision { module: string; chemin: string; corps: unknown; }

export function requeteAccord(d: Demande): RequeteDecision {
  switch (d.type) {
    case 'remboursement': return { module: 'ventes', chemin: `remboursements-provision/${d.id}/decision`, corps: { valider: true } };
    case 'plafond': return { module: 'ventes', chemin: `clients/${d.id}/plafond/validation`, corps: {} };
    case 'commande': return { module: 'achats', chemin: `bons-commande/${d.id}/validation`, corps: {} };
    case 'fournisseur': return { module: 'achats', chemin: `fournisseurs/${d.id}/validation`, corps: {} };
  }
}

/** Null quand l'API n'a pas de refus pour ce type : la demande reste alors en attente. */
export function requeteRefus(d: Demande): RequeteDecision | null {
  switch (d.type) {
    case 'remboursement': return { module: 'ventes', chemin: `remboursements-provision/${d.id}/decision`, corps: { valider: false } };
    case 'commande': return { module: 'achats', chemin: `bons-commande/${d.id}/annulation`, corps: {} };
    default: return null;
  }
}
