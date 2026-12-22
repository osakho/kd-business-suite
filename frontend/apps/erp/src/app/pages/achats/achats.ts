import { httpResource } from '@angular/common/http';
import { Component, computed, inject, signal } from '@angular/core';
import { BonCommande, COULEUR_STATUT, Fournisseur } from '../../core/api/modeles';
import { Permissions } from '../../core/auth/permissions';
import { SessionService } from '../../core/auth/session.service';
import { CleTraduction } from '../../core/i18n/dictionnaires';
import { FormatsService } from '../../core/i18n/formats.service';
import { TraductionService } from '../../core/i18n/traduction.service';
import { SocieteService } from '../../core/societe/societe.service';

@Component({
  selector: 'app-achats',
  template: `
    <div class="page">
      <h1>{{ i18n.t('menu.achats') }}</h1>
      <div class="info">{{ i18n.t('achats.regle') }}</div>
      @if (erreur() ?? erreurLecture(); as e) { <p class="erreur" role="alert">{{ e }}</p> }

      <h2>{{ i18n.t('achats.commandes') }}</h2>
      <div class="tableau">
        <table>
          <thead>
            <tr>
              <th scope="col">{{ i18n.t('achats.numero') }}</th>
              <th scope="col">{{ i18n.t('achats.fournisseur') }}</th>
              <th scope="col">{{ i18n.t('achats.recu') }}</th>
              <th scope="col" class="nombre">{{ i18n.t('commun.total') }}</th>
              <th scope="col">{{ i18n.t('commun.statut') }}</th>
              <th scope="col"></th>
            </tr>
          </thead>
          <tbody>
            @for (b of listeBons(); track b.id) {
              <tr>
                <td><strong>{{ b.numero }}</strong><br /><span class="secondaire">{{ f.acteur(b.creeParId) }}</span></td>
                <td>{{ nomFournisseur(b.fournisseurId) }}</td>
                <td>
                  @for (l of b.lignes; track l.id) {
                    <div>{{ l.designation }} : <strong>{{ f.nombre(l.quantiteRecue) }} / {{ f.nombre(l.quantite) }}</strong></div>
                  }
                </td>
                <td class="nombre"><strong>{{ f.montant(b.total, b.devise) }}</strong></td>
                <td><span class="badge {{ couleur[b.statut] }}">{{ i18n.t(cle(b.statut)) }}</span></td>
                <td class="nombre">
                  @if (b.statut === 'EnAttenteValidation' && peutValiderCommande()) {
                    <button class="principal" type="button" [disabled]="envoi()" (click)="valider('bons-commande/' + b.id)">{{ i18n.t('commun.valider') }}</button>
                  }
                </td>
              </tr>
            } @empty {
              <tr><td colspan="6">{{ i18n.t(bons.isLoading() ? 'commun.chargement' : 'commun.vide') }}</td></tr>
            }
          </tbody>
        </table>
      </div>

      <h2>{{ i18n.t('achats.fournisseurs') }}</h2>
      <div class="tableau">
        <table>
          <thead>
            <tr>
              <th scope="col">Code</th>
              <th scope="col">{{ i18n.t('achats.fournisseur') }}</th>
              <th scope="col">{{ i18n.t('commun.statut') }}</th>
              <th scope="col"></th>
            </tr>
          </thead>
          <tbody>
            @for (x of listeFournisseurs(); track x.id) {
              <tr>
                <td class="secondaire">{{ x.code }}</td>
                <td><strong>{{ x.raisonSociale }}</strong></td>
                <td><span class="badge {{ couleur[x.statut] }}">{{ i18n.t(cle(x.statut)) }}</span></td>
                <td class="nombre">
                  @if (x.statut === 'EnAttenteValidation' && peutValiderFournisseur()) {
                    <button class="principal" type="button" [disabled]="envoi()" (click)="valider('fournisseurs/' + x.id)">{{ i18n.t('commun.valider') }}</button>
                  }
                </td>
              </tr>
            } @empty {
              <tr><td colspan="4">{{ i18n.t(fournisseurs.isLoading() ? 'commun.chargement' : 'commun.vide') }}</td></tr>
            }
          </tbody>
        </table>
      </div>
    </div>
  `,
})
export class Achats {
  protected readonly i18n = inject(TraductionService);
  protected readonly f = inject(FormatsService);
  protected readonly societe = inject(SocieteService);
  private readonly session = inject(SessionService);

  protected readonly couleur = COULEUR_STATUT;
  protected readonly bons = httpResource<BonCommande[]>(() => this.societe.url('achats', 'bons-commande'));
  protected readonly fournisseurs = httpResource<Fournisseur[]>(() => this.societe.url('achats', 'fournisseurs'));
  protected readonly listeBons = computed(() => (this.bons.hasValue() ? this.bons.value() : []));
  protected readonly listeFournisseurs = computed(() => (this.fournisseurs.hasValue() ? this.fournisseurs.value() : []));
  protected readonly erreurLecture = computed(() => {
    const e = this.bons.error() ?? this.fournisseurs.error();
    return e ? this.societe.messageErreur(e) : null;
  });
  protected readonly peutValiderCommande = computed(() => this.session.aLaPermission(Permissions.commandesValider));
  protected readonly peutValiderFournisseur = computed(() => this.session.aLaPermission(Permissions.fournisseursValider));
  protected readonly envoi = signal(false);
  protected readonly erreur = signal<string | null>(null);

  protected cle(statut: string): CleTraduction {
    return `statut.${statut}` as CleTraduction;
  }

  protected nomFournisseur(id: string): string {
    return this.listeFournisseurs().find((x) => x.id === id)?.raisonSociale ?? '';
  }

  protected valider(ressource: string): void {
    const url = this.societe.url('achats', `${ressource}/validation`);
    if (!url || this.envoi()) return;
    this.envoi.set(true);
    this.erreur.set(null);
    this.societe.poster(url, {}).subscribe({
      next: () => {
        this.envoi.set(false);
        this.bons.reload();
        this.fournisseurs.reload();
      },
      error: (e: unknown) => {
        this.envoi.set(false);
        this.erreur.set(this.societe.messageErreur(e));
      },
    });
  }
}
