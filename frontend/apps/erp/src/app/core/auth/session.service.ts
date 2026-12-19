import { Injectable, computed, signal } from '@angular/core';

export interface Utilisateur {
  id: string;
  nom: string;
  role: string;
  societes: string[];
  permissions: string[];
}

/** Profils de démonstration (développement uniquement) : la connexion OIDC réelle (Keycloak, D10) remplacera ce sélecteur. */
export const PROFILS_DEMO: Utilisateur[] = [
  {
    id: '00000000-0000-0000-0000-0000000000d1',
    nom: 'Directeur général',
    role: 'PDG',
    societes: ['01940000-0000-7000-8000-0000000000a1', '01940000-0000-7000-8000-0000000000b1'],
    permissions: [
      'organisation.lire', 'parametres.lire', 'audit.lire', 'ventes.lire', 'stocks.lire',
      'validations.decider', 'tableau-bord-pdg.lire',
    ],
  },
  {
    id: '00000000-0000-0000-0000-0000000000c1',
    nom: 'Caissier KD MARKET',
    role: 'CAIS',
    societes: ['01940000-0000-7000-8000-0000000000a1'],
    permissions: ['organisation.lire', 'ventes.creer', 'ventes.lire', 'caisse.cloturer'],
  },
  {
    id: '00000000-0000-0000-0000-0000000000e1',
    nom: 'Administrateur technique',
    role: 'ADM',
    societes: ['01940000-0000-7000-8000-0000000000a1', '01940000-0000-7000-8000-0000000000b1'],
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
