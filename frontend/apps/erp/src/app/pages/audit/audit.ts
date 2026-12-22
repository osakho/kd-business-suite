import { HttpClient, HttpParams } from '@angular/common/http';
import { Component, computed, effect, inject, signal, untracked } from '@angular/core';
import { Subscription } from 'rxjs';
import { LigneJournal, PageJournal, VerificationAudit } from '../../core/api/modeles';
import { Permissions } from '../../core/auth/permissions';
import { PROFILS_DEMO, SessionService } from '../../core/auth/session.service';
import { CleTraduction } from '../../core/i18n/dictionnaires';
import { FormatsService } from '../../core/i18n/formats.service';
import { TraductionService } from '../../core/i18n/traduction.service';
import { SocieteService } from '../../core/societe/societe.service';
import { changements, lisible } from './changements';

const UUID = /^[0-9a-f]{8}-[0-9a-f-]{27}$/i;
const DATE = /^\d{4}-\d{2}-\d{2}T/;

/** Journal d'audit de la société (RM-001) : qui, quand, quoi, pourquoi, avec les valeurs avant et après. */
@Component({
  selector: 'app-audit',
  template: `
    <div class="page">
      <div class="entete-carte">
        <h1>{{ i18n.t('menu.audit') }}</h1>
        @if (peutVerifier) { <button type="button" [disabled]="verification() === 'encours'" (click)="verifier()">{{ i18n.t('audit.verifier') }}</button> }
      </div>
      <div class="info">{{ i18n.t('audit.regle') }}</div>
      @if (resultat(); as r) {
        <p [class]="r.estIntegre ? 'succes' : 'erreur'" role="status">
          {{ i18n.t(r.estIntegre ? 'audit.integre' : 'audit.altere') }} ({{ f.nombre(r.lignesVerifiees) }})@if (r.detail) { : {{ r.detail }} }
        </p>
      }
      @if (erreur(); as e) { <p class="erreur" role="alert">{{ e }}</p> }
      @if (!valeursVisibles()) { <p class="secondaire">{{ i18n.t('audit.sansValeurs') }}</p> }

      <div class="saisie">
        <label>{{ i18n.t('audit.domaine') }}
          <select (change)="domaine.set($any($event.target).value)">
            <option value="">{{ i18n.t('audit.tous') }}</option>
            @for (d of domaines; track d) { <option [value]="d">{{ i18n.t(cle('audit.domaine.' + d)) }}</option> }
          </select>
        </label>
        <label>{{ i18n.t('audit.action') }}
          <select (change)="action.set($any($event.target).value)">
            <option value="">{{ i18n.t('audit.tous') }}</option>
            @for (a of actions; track a) { <option [value]="a">{{ i18n.t(cle('audit.action.' + a)) }}</option> }
          </select>
        </label>
        <label>{{ i18n.t('stocks.acteur') }}
          <select (change)="acteur.set($any($event.target).value)">
            <option value="">{{ i18n.t('audit.tous') }}</option>
            @for (p of acteurs; track p.id) { <option [value]="p.id">{{ p.nom }}</option> }
          </select>
        </label>
      </div>

      <div class="tableau">
        <table>
          <thead>
            <tr>
              <th scope="col">{{ i18n.t('stocks.date') }}</th>
              <th scope="col">{{ i18n.t('stocks.acteur') }}</th>
              <th scope="col">{{ i18n.t('audit.action') }}</th>
              <th scope="col">{{ i18n.t('audit.objet') }}</th>
              <th scope="col">{{ i18n.t('stocks.motif') }}</th>
              <th scope="col"></th>
            </tr>
          </thead>
          <tbody>
            @for (l of lignes(); track l.numero) {
              <tr>
                <td>{{ f.date(l.dateUtc) }}<br /><span class="secondaire">n° {{ l.numero }}</span></td>
                <td>{{ l.utilisateurId ? f.acteur(l.utilisateurId) : '' }}</td>
                <td><span class="badge {{ couleur[l.action] }}">{{ i18n.t(cle('audit.action.' + l.action)) }}</span></td>
                <td><strong>{{ lisible(l.entite) }}</strong></td>
                <td>{{ l.motif }}</td>
                <td class="nombre">
                  @if (valeursVisibles()) {
                    <button type="button" [attr.aria-expanded]="ouverte() === l.numero" (click)="basculer(l)">{{ i18n.t(ouverte() === l.numero ? 'commun.fermer' : 'audit.detail') }}</button>
                  }
                </td>
              </tr>
              @if (ouverte() === l.numero) {
                <tr class="detail">
                  <td colspan="6">
                    <table>
                      <thead><tr><th scope="col">{{ i18n.t('audit.champ') }}</th><th scope="col">{{ i18n.t('audit.avant') }}</th><th scope="col">{{ i18n.t('audit.apres') }}</th></tr></thead>
                      <tbody>
                        @for (c of details(); track c.champ) {
                          <tr><td>{{ lisible(c.champ) }}</td><td>{{ valeur(c.avant) }}</td><td><strong>{{ valeur(c.apres) }}</strong></td></tr>
                        }
                      </tbody>
                    </table>
                    <span class="secondaire">{{ i18n.t('audit.correlation') }} : <span dir="ltr">{{ l.correlationId }}</span></span>
                  </td>
                </tr>
              }
            } @empty {
              <tr><td colspan="6">{{ i18n.t(chargement() ? 'commun.chargement' : 'commun.vide') }}</td></tr>
            }
          </tbody>
        </table>
      </div>
      @if (suivant(); as s) { <button type="button" class="suite" [disabled]="chargement()" (click)="charger(s)">{{ i18n.t('audit.plus') }}</button> }
    </div>
  `,
  styles: `
    p { margin: 0; }
    .detail > td { background: var(--kd-surface-2); }
    .detail table { margin-block-end: .6rem; }
    .detail td { overflow-wrap: anywhere; }
    .suite { align-self: center; }
  `,
})
export class Audit {
  protected readonly i18n = inject(TraductionService);
  protected readonly f = inject(FormatsService);
  private readonly societe = inject(SocieteService);
  private readonly http = inject(HttpClient);

  protected readonly domaines = ['sales', 'payments', 'inventory', 'procurement', 'catalog', 'org', 'config'];
  protected readonly actions = ['Creation', 'Modification', 'Suppression'];
  protected readonly acteurs = PROFILS_DEMO;
  protected readonly couleur: Record<string, string> = { Creation: 'vert', Modification: 'orange', Suppression: 'rouge' };
  protected readonly peutVerifier = inject(SessionService).aLaPermission(Permissions.auditVerifier);
  protected readonly lisible = lisible;

  protected readonly domaine = signal('');
  protected readonly action = signal('');
  protected readonly acteur = signal('');
  protected readonly lignes = signal<LigneJournal[]>([]);
  protected readonly suivant = signal<number | null>(null);
  protected readonly valeursVisibles = signal(true);
  protected readonly chargement = signal(false);
  protected readonly erreur = signal<string | null>(null);
  protected readonly ouverte = signal<number | null>(null);
  protected readonly details = computed(() => {
    const ligne = this.lignes().find((l) => l.numero === this.ouverte());
    return ligne ? changements(ligne) : [];
  });
  protected readonly verification = signal<VerificationAudit | 'encours' | null>(null);
  protected readonly resultat = computed(() => {
    const v = this.verification();
    return v === 'encours' ? null : v;
  });

  private readonly url = computed(() => {
    const id = this.societe.active()?.id;
    return id ? `/api/v1/audit/societes/${id}/journal` : undefined;
  });
  private enCours?: Subscription;

  constructor() {
    // Nouvelle société ou nouveau filtre : on repart de la ligne la plus récente.
    effect((nettoyer) => {
      this.url();
      this.domaine();
      this.action();
      this.acteur();
      untracked(() => this.charger());
      nettoyer(() => this.enCours?.unsubscribe());
    });
  }

  protected cle(cle: string): CleTraduction {
    return cle as CleTraduction;
  }

  protected basculer(ligne: LigneJournal): void {
    this.ouverte.update((n) => (n === ligne.numero ? null : ligne.numero));
  }

  protected charger(avant?: number): void {
    const url = this.url();
    if (!url) return;
    if (avant === undefined) {
      this.lignes.set([]);
      this.suivant.set(null);
      this.ouverte.set(null);
    }
    let params = new HttpParams();
    for (const [nom, valeur] of Object.entries({ domaine: this.domaine(), action: this.action(), utilisateurId: this.acteur(), avant: avant ?? '' })) {
      if (valeur !== '') params = params.set(nom, valeur);
    }
    this.chargement.set(true);
    this.erreur.set(null);
    this.enCours = this.http.get<PageJournal>(url, { params }).subscribe({
      next: (page) => {
        this.chargement.set(false);
        this.lignes.update((l) => [...l, ...page.lignes]);
        this.suivant.set(page.suivant);
        this.valeursVisibles.set(page.valeursVisibles);
      },
      error: (e: unknown) => {
        this.chargement.set(false);
        this.erreur.set(this.societe.messageErreur(e));
      },
    });
  }

  protected verifier(): void {
    this.verification.set('encours');
    this.erreur.set(null);
    this.http.get<VerificationAudit>('/api/v1/audit/verification').subscribe({
      next: (v) => this.verification.set(v),
      error: (e: unknown) => {
        this.verification.set(null);
        this.erreur.set(this.societe.messageErreur(e));
      },
    });
  }

  protected valeur(v: unknown): string {
    if (v === null || v === undefined) return '—';
    if (typeof v === 'number') return this.f.nombre(v, 4);
    if (typeof v === 'boolean') return this.i18n.t(v ? 'commun.oui' : 'commun.non');
    if (typeof v !== 'string') return JSON.stringify(v);
    if (UUID.test(v)) return this.f.acteur(v);
    return DATE.test(v) ? this.f.date(/(Z|[+-]\d{2}:\d{2})$/.test(v) ? v : `${v}Z`) : v;
  }
}
