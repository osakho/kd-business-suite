import { HttpClient } from '@angular/common/http';
import { Component, inject } from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { catchError, map, of } from 'rxjs';
import { TraductionService } from '../../core/i18n/traduction.service';

interface Societe { id: string; code: string; raisonSociale: string; deviseParDefaut: string; }

@Component({
  selector: 'app-organisation',
  template: `
    <h1>{{ i18n.t('organisation.societes') }}</h1>
    @if (societes(); as r) {
      @if (r.erreur) {
        <p class="erreur">API : {{ r.erreur }} (la connexion OIDC réelle arrive avec la story F-05 côté front).</p>
      } @else {
        <ul>
          @for (s of r.donnees; track s.id) { <li><strong>{{ s.code }}</strong> — {{ s.raisonSociale }} ({{ s.deviseParDefaut }})</li> }
        </ul>
      }
    }
  `,
})
export class Organisation {
  protected readonly i18n = inject(TraductionService);
  protected readonly societes = toSignal(
    inject(HttpClient).get<Societe[]>('/api/v1/organisation/societes').pipe(
      map((donnees) => ({ donnees, erreur: null as string | null })),
      catchError((e: { status: number }) => of({ donnees: [] as Societe[], erreur: `HTTP ${e.status}` })),
    ),
  );
}
