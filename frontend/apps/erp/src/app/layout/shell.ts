import { Component, computed, inject } from '@angular/core';
import { Router, RouterLink, RouterLinkActive, RouterOutlet } from '@angular/router';
import { SessionService } from '../core/auth/session.service';
import { LANGUES, Langue } from '../core/i18n/dictionnaires';
import { TraductionService } from '../core/i18n/traduction.service';
import { ThemeService } from '../core/theme/theme.service';
import { menuPour } from './menu';

@Component({
  selector: 'app-shell',
  imports: [RouterOutlet, RouterLink, RouterLinkActive],
  template: `
    <header class="barre">
      <strong>{{ i18n.t('app.titre') }}</strong>
      <span class="espace"></span>
      <select aria-label="Langue" [value]="i18n.langue()" (change)="changerLangue($event)">
        @for (l of langues; track l.code) {
          <option [value]="l.code">{{ l.libelle }}</option>
        }
      </select>
      <button type="button" (click)="theme.basculer()" [attr.aria-label]="i18n.t('action.theme')">
        {{ theme.theme() === 'clair' ? '☾' : '☀' }}
      </button>
      <span class="utilisateur">{{ session.utilisateur()?.nom }} · {{ session.utilisateur()?.role }}</span>
      <button type="button" (click)="deconnecter()">{{ i18n.t('action.deconnexion') }}</button>
    </header>
    <div class="corps">
      <nav class="menu" aria-label="Menu principal">
        @for (e of menu(); track e.chemin) {
          <a [routerLink]="e.chemin" routerLinkActive="actif">{{ i18n.t(e.libelle) }}</a>
        }
      </nav>
      <main><router-outlet /></main>
    </div>
  `,
  styleUrl: './shell.scss',
})
export class Shell {
  protected readonly session = inject(SessionService);
  protected readonly i18n = inject(TraductionService);
  protected readonly theme = inject(ThemeService);
  private readonly router = inject(Router);
  protected readonly langues = LANGUES;
  protected readonly menu = computed(() => {
    this.session.utilisateur(); // dépendance : le menu se recalcule au changement d'utilisateur
    return menuPour((p) => this.session.aLaPermission(p));
  });

  protected changerLangue(evenement: Event): void {
    this.i18n.changer((evenement.target as HTMLSelectElement).value as Langue);
  }

  protected deconnecter(): void {
    this.session.deconnecter();
    void this.router.navigateByUrl('/connexion');
  }
}
