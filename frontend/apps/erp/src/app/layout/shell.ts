import { Component, computed, inject } from '@angular/core';
import { Router, RouterLink, RouterLinkActive, RouterOutlet } from '@angular/router';
import { SessionService } from '../core/auth/session.service';
import { LANGUES, Langue } from '../core/i18n/dictionnaires';
import { TraductionService } from '../core/i18n/traduction.service';
import { ThemeService } from '../core/theme/theme.service';
import { SocieteService } from '../core/societe/societe.service';
import { menuPour } from './menu';

@Component({
  selector: 'app-shell',
  imports: [RouterOutlet, RouterLink, RouterLinkActive],
  template: `
    <nav class="menu" aria-label="Menu principal">
      <div class="marque">
        <span class="logo">KD</span>
        <span><strong>{{ i18n.t('app.titre') }}</strong><small>{{ i18n.t('app.sousTitre') }}</small></span>
      </div>
      <div class="groupe">
        <span class="titre-groupe">{{ i18n.t('menu.operations') }}</span>
        @for (e of disponibles(); track e.chemin) {
          <a [routerLink]="e.chemin" routerLinkActive="actif" ariaCurrentWhenActive="page">{{ i18n.t(e.libelle) }}</a>
        }
      </div>
      @if (aVenir().length) {
        <div class="groupe">
          <span class="titre-groupe">{{ i18n.t('menu.aVenir') }}</span>
          @for (e of aVenir(); track e.chemin) {
            <span class="a-venir">{{ i18n.t(e.libelle) }}</span>
          }
        </div>
      }
      <div class="utilisateur">
        <span>{{ session.utilisateur()?.nom }} · {{ session.utilisateur()?.role }}</span>
        <button type="button" (click)="deconnecter()">{{ i18n.t('action.deconnexion') }}</button>
      </div>
    </nav>
    <div class="corps">
      <header class="barre">
        <div class="societes" role="group" [attr.aria-label]="i18n.t('commun.societe')">
          @for (s of societe.liste(); track s.id) {
            <button type="button" [class.choisie]="s.id === societe.active()?.id" [attr.aria-pressed]="s.id === societe.active()?.id" (click)="societe.choisir(s.id)">
              {{ s.raisonSociale }}
            </button>
          }
        </div>
        <span class="espace"></span>
        <select aria-label="Langue" [value]="i18n.langue()" (change)="changerLangue($event)">
          @for (l of langues; track l.code) {
            <option [value]="l.code" [selected]="l.code === i18n.langue()">{{ l.libelle }}</option>
          }
        </select>
        <button type="button" (click)="theme.basculer()" [attr.aria-label]="i18n.t('action.theme')">
          {{ theme.theme() === 'clair' ? '☾' : '☀' }}
        </button>
      </header>
      <main>
        @if (societe.societes.error(); as e) {
          <p class="erreur" role="alert">{{ societe.messageErreur(e) }}</p>
        }
        <router-outlet />
      </main>
    </div>
  `,
  styleUrl: './shell.scss',
})
export class Shell {
  protected readonly session = inject(SessionService);
  protected readonly i18n = inject(TraductionService);
  protected readonly theme = inject(ThemeService);
  protected readonly societe = inject(SocieteService);
  private readonly router = inject(Router);
  protected readonly langues = LANGUES;
  private readonly menu = computed(() => menuPour((p) => this.session.aLaPermission(p)));
  protected readonly disponibles = computed(() => this.menu().filter((e) => !e.aVenir));
  protected readonly aVenir = computed(() => this.menu().filter((e) => e.aVenir));

  protected changerLangue(evenement: Event): void {
    this.i18n.changer((evenement.target as HTMLSelectElement).value as Langue);
  }

  protected deconnecter(): void {
    this.session.deconnecter();
    void this.router.navigateByUrl('/connexion');
  }
}
