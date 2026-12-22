import { Injectable, computed, signal } from '@angular/core';

export interface Utilisateur {
  id: string;
  nom: string;
  role: string;
  societes: string[];
  permissions: string[];
}

const KDM = '01940000-0000-7000-8000-0000000000a1';
const KDB = '01940000-0000-7000-8000-0000000000b1';

/**
 * Profils de démonstration (développement uniquement) : la connexion OIDC réelle (Keycloak, D10) remplacera ce sélecteur.
 * Miroir de ProfilDemo.cs (identifiants) et de Catalogue.cs (permissions). Ici on ne fait que masquer : l'API tranche.
 */
export const PROFILS_DEMO: Utilisateur[] = [
  {
    id: '00000000-0000-0000-0000-0000000000d1',
    nom: 'Directeur général',
    role: 'PDG',
    societes: [KDM, KDB],
    permissions: [
      'organisation.lire', 'parametres.lire', 'audit.lire', 'audit.verifier', 'ventes.lire', 'catalogue.lire', 'stocks.lire', 'achats.lire',
      'commandes.valider', 'fournisseurs.valider', 'validations.decider', 'tableau-bord-pdg.lire',
      'clients.lire', 'clients.valider-plafond', 'credit.debloquer', 'provisions.lire', 'provisions.valider-remboursement',
      'provisions.valider-remboursement-majeur',
    ],
  },
  {
    id: '00000000-0000-0000-0000-0000000000f1',
    nom: 'Chef financier',
    role: 'FIN',
    societes: [KDM, KDB],
    permissions: [
      'organisation.lire', 'parametres.lire', 'audit.lire', 'ventes.lire', 'catalogue.lire', 'stocks.lire', 'achats.lire',
      'fournisseurs.valider', 'caisse.cloturer', 'validations.decider',
      'clients.lire', 'clients.gerer', 'clients.valider-plafond', 'provisions.lire', 'provisions.valider-remboursement',
    ],
  },
  {
    id: '00000000-0000-0000-0000-0000000000f2',
    nom: 'Responsable des ventes',
    role: 'VTE',
    societes: [KDM],
    permissions: [
      'organisation.lire', 'catalogue.lire', 'stocks.lire', 'ventes.lire', 'ventes.creer',
      'clients.lire', 'clients.gerer', 'provisions.lire', 'provisions.deposer', 'provisions.demander-remboursement',
    ],
  },
  {
    id: '00000000-0000-0000-0000-0000000000a1',
    nom: 'Acheteur KD MARKET',
    role: 'ACH',
    societes: [KDM],
    permissions: ['organisation.lire', 'catalogue.lire', 'stocks.lire', 'achats.lire'],
  },
  {
    id: '00000000-0000-0000-0000-0000000000b1',
    nom: 'Magasinier',
    role: 'MAG',
    societes: [KDM, KDB],
    permissions: ['organisation.lire', 'catalogue.lire', 'stocks.lire', 'stocks.mouvementer'],
  },
  {
    id: '00000000-0000-0000-0000-0000000000c1',
    nom: 'Caissier KD MARKET',
    role: 'CAIS',
    societes: [KDM],
    permissions: ['organisation.lire', 'catalogue.lire', 'ventes.creer', 'ventes.lire', 'caisse.cloturer', 'clients.lire', 'provisions.lire', 'provisions.deposer'],
  },
  {
    id: '00000000-0000-0000-0000-0000000000e1',
    nom: 'Administrateur technique',
    role: 'ADM',
    societes: [KDM, KDB],
    permissions: ['organisation.lire', 'organisation.modifier', 'audit.lire'],
  },
];

const CLE_STOCKAGE = 'kd.session';

@Injectable({ providedIn: 'root' })
export class SessionService {
  private readonly _utilisateur = signal<Utilisateur | null>(SessionService.restaurer());

  readonly utilisateur = this._utilisateur.asReadonly();
  readonly estConnecte = computed(() => this._utilisateur() !== null);
  private readonly permissions = computed(() => new Set(this._utilisateur()?.permissions ?? []));

  aLaPermission(code: string): boolean {
    return this.permissions().has(code);
  }

  connecter(utilisateur: Utilisateur): void {
    this._utilisateur.set(utilisateur);
    sessionStorage.setItem(CLE_STOCKAGE, JSON.stringify(utilisateur));
  }

  deconnecter(): void {
    this._utilisateur.set(null);
    sessionStorage.removeItem(CLE_STOCKAGE);
  }

  private static restaurer(): Utilisateur | null {
    const brut = typeof sessionStorage === 'undefined' ? null : sessionStorage.getItem(CLE_STOCKAGE);
    return brut ? (JSON.parse(brut) as Utilisateur) : null;
  }
}
