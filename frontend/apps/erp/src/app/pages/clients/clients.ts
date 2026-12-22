import { httpResource } from '@angular/common/http';
import { Component, computed, inject, linkedSignal, signal } from '@angular/core';
import { Client } from '../../core/api/modeles';
import { Permissions } from '../../core/auth/permissions';
import { SessionService } from '../../core/auth/session.service';
import { CleTraduction } from '../../core/i18n/dictionnaires';
import { FormatsService } from '../../core/i18n/formats.service';
import { TraductionService } from '../../core/i18n/traduction.service';
import { SocieteService } from '../../core/societe/societe.service';
import { FicheClient } from './fiche-client';

@Component({
  selector: 'app-clients',
  imports: [FicheClient],
  template: `
    <div class="page">
      <div class="entete-carte">
        <h1>{{ i18n.t('menu.clients') }}</h1>
        @if (peutGerer()) {
          <button type="button" [attr.aria-expanded]="creation()" (click)="creation.set(!creation())">{{ i18n.t(creation() ? 'commun.fermer' : 'clients.nouveau') }}</button>
        }
      </div>
      <div class="info">{{ i18n.t('clients.regle') }}</div>

      @if (creation()) {
        <form class="carte saisie" (submit)="creer($event)">
          <label>{{ i18n.t('clients.code') }} <input name="code" required maxlength="20" /></label>
          <label class="large">{{ i18n.t('clients.nom') }} <input name="nom" required maxlength="200" /></label>
          <label>{{ i18n.t('stocks.type') }}
            <select name="type">
              @for (t of types; track t) { <option [value]="t">{{ i18n.t(cle('typeClient.' + t)) }}</option> }
            </select>
          </label>
          <label>{{ i18n.t('clients.telephone') }} <input name="telephone" type="tel" maxlength="30" /></label>
          <label>{{ i18n.t('clients.plafond') }} ({{ societe.active()?.deviseParDefaut }}) <input name="plafond" type="number" min="0" step="0.01" value="0" required /></label>
          <button class="principal" type="submit" [disabled]="envoi()">{{ i18n.t('commun.enregistrer') }}</button>
        </form>
      }
      @if (erreur(); as e) { <p class="erreur" role="alert">{{ e }}</p> }

      @if (clients.error(); as e) {
        <p class="erreur" role="alert">{{ societe.messageErreur(e) }}</p>
      } @else {
        <div class="tableau">
          <table>
            <thead>
              <tr>
                <th scope="col">{{ i18n.t('clients.client') }}</th>
                <th scope="col">{{ i18n.t('stocks.type') }}</th>
                <th scope="col" class="nombre">{{ i18n.t('clients.plafond') }}</th>
                <th scope="col">{{ i18n.t('commun.statut') }}</th>
                <th scope="col"></th>
              </tr>
            </thead>
            <tbody>
              @for (c of liste(); track c.id) {
                <tr [class.choisie]="c.id === choisi()?.id">
                  <td><strong>{{ c.nom }}</strong><br /><span class="secondaire">{{ c.code }}</span></td>
                  <td>{{ i18n.t(cle('typeClient.' + c.type)) }}</td>
                  <td class="nombre">{{ c.plafondCredit ? f.montant(c.plafondCredit, c.devise) : i18n.t('clients.sansCredit') }}</td>
                  <td>
                    @if (c.bloque) { <span class="badge rouge">{{ i18n.t('etat.bloque') }}</span> }
                    @if (c.plafondPropose !== null) { <span class="badge orange">{{ i18n.t('etat.hausse') }}</span> }
                    @if (!c.bloque && c.plafondPropose === null) { <span class="badge vert">{{ i18n.t('statut.Actif') }}</span> }
                  </td>
                  <td class="nombre"><button type="button" [attr.aria-label]="i18n.t('commun.ouvrir') + ' : ' + c.nom" (click)="ouvrir(c.id)">{{ i18n.t('commun.ouvrir') }}</button></td>
                </tr>
              } @empty {
                <tr><td colspan="5">{{ i18n.t(clients.isLoading() ? 'commun.chargement' : 'commun.vide') }}</td></tr>
              }
            </tbody>
          </table>
        </div>
      }

      @for (c of fiche(); track c.id) {
        <app-fiche-client id="fiche" [client]="c" (modifie)="clients.reload()" (ferme)="choix.set(null)" />
      }
    </div>
  `,
  styles: `tr.choisie td { background: var(--kd-bleu-doux); } .badge + .badge { margin-inline-start: .3rem; }`,
})
export class Clients {
  protected readonly i18n = inject(TraductionService);
  protected readonly f = inject(FormatsService);
  protected readonly societe = inject(SocieteService);
  private readonly session = inject(SessionService);

  protected readonly types = ['Particulier', 'Pro', 'Revendeur'];
  protected readonly clients = httpResource<Client[]>(() => this.societe.url('ventes', 'clients'));
  protected readonly liste = computed(() => (this.clients.hasValue() ? this.clients.value() : []));
  /** Revient à « aucun » quand la société change. */
  protected readonly choix = linkedSignal<string | undefined, string | null>({ source: () => this.societe.active()?.id, computation: () => null });
  protected readonly choisi = computed(() => this.liste().find((c) => c.id === this.choix()));
  /** Liste d'un seul élément, suivie par identifiant : changer de client recrée la fiche, donc vide ses formulaires. */
  protected readonly fiche = computed(() => this.liste().filter((c) => c.id === this.choix()));
  protected readonly peutGerer = computed(() => this.session.aLaPermission(Permissions.clientsGerer));
  protected readonly creation = signal(false);
  protected readonly envoi = signal(false);
  protected readonly erreur = signal<string | null>(null);

  protected cle(cle: string): CleTraduction {
    return cle as CleTraduction;
  }

  protected ouvrir(id: string): void {
    this.choix.set(id);
    setTimeout(() => document.getElementById('fiche')?.scrollIntoView({ behavior: 'smooth', block: 'start' }));
  }

  protected creer(evenement: Event): void {
    evenement.preventDefault();
    const saisie = new FormData(evenement.target as HTMLFormElement);
    const url = this.societe.url('ventes', 'clients');
    if (!url || this.envoi()) return;
    this.envoi.set(true);
    this.erreur.set(null);
    const corps = {
      code: saisie.get('code'), nom: saisie.get('nom'), type: saisie.get('type'),
      telephone: saisie.get('telephone') || null, plafondCredit: Number(saisie.get('plafond')),
    };
    this.societe.poster(url, corps).subscribe({
      next: (client) => {
        this.envoi.set(false);
        this.creation.set(false);
        this.clients.reload();
        this.choix.set((client as Client).id);
      },
      error: (e: unknown) => {
        this.envoi.set(false);
        this.erreur.set(this.societe.messageErreur(e));
      },
    });
  }
}
