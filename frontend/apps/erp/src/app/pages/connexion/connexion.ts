import { Component, inject } from '@angular/core';
import { Router } from '@angular/router';
import { PROFILS_DEMO, SessionService, Utilisateur } from '../../core/auth/session.service';
import { TraductionService } from '../../core/i18n/traduction.service';

@Component({
  selector: 'app-connexion',
  template: `
    <section class="carte">
      <h1>{{ i18n.t('connexion.titre') }}</h1>
      <p>{{ i18n.t('connexion.aide') }}</p>
      @for (p of profils; track p.id) {
        <button type="button" (click)="choisir(p)">{{ p.nom }} ({{ p.role }})</button>
      }
    </section>
  `,
  styles: `
    .carte { max-inline-size: 26rem; margin: 10vh auto; padding: 2rem; display: grid; gap: .75rem;
      background: var(--kd-surface); border: 1px solid var(--kd-bordure); border-radius: .75rem; }
  `,
})
export class Connexion {
  protected readonly i18n = inject(TraductionService);
  private readonly session = inject(SessionService);
  private readonly router = inject(Router);
  protected readonly profils = PROFILS_DEMO;

  protected choisir(profil: Utilisateur): void {
    this.session.connecter(profil);
    void this.router.navigateByUrl('/tableau-bord');
  }
}
