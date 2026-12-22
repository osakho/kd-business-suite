import { Component, computed, inject, linkedSignal, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import { SessionService } from '../../core/auth/session.service';
import { CleTraduction } from '../../core/i18n/dictionnaires';
import { FormatsService } from '../../core/i18n/formats.service';
import { TraductionService } from '../../core/i18n/traduction.service';
import { SocieteService } from '../../core/societe/societe.service';
import { Demande, RequeteDecision, obstacle, requeteAccord, requeteRefus } from '../../core/validations/demandes';
import { DemandesService } from '../../core/validations/demandes.service';

/** File unique des opérations qui attendent une deuxième personne (RM-007). */
@Component({
  selector: 'app-validations',
  imports: [RouterLink],
  providers: [DemandesService],
  template: `
    <div class="page">
      <h1>{{ i18n.t('menu.validations') }}</h1>
      <div class="info">{{ i18n.t('valid.regle') }}</div>
      @if (erreur() ?? erreurLecture(); as e) { <p class="erreur" role="alert">{{ e }}</p> }
      @if (succes(); as s) { <p class="succes" role="status">{{ s }}</p> }

      @for (groupe of groupes(); track groupe.titre) {
        <h2>{{ i18n.t(groupe.titre) }} ({{ groupe.lignes.length }})</h2>
        @for (l of groupe.lignes; track l.demande.id) {
          <section class="carte demande">
            <div class="large">
              <span class="badge {{ couleur[l.demande.type] }}">{{ i18n.t(cle('valid.type.' + l.demande.type)) }}</span>
              @if (l.demande.reservePdg) { <span class="badge bleu">{{ i18n.t('clients.reservePdg') }}</span> }
              <strong class="titre"><a [routerLink]="l.demande.lien">{{ l.demande.titre }}</a></strong>
              @if (l.demande.detail) { <span>{{ l.demande.detail }}</span> }
              @if (l.demande.demandeurId; as d) { <span class="secondaire">{{ i18n.t('clients.demandeePar') }} {{ f.acteur(d) }}</span> }
            </div>
            @if (l.demande.montant !== null) { <span class="chiffre">{{ f.montant(l.demande.montant, l.demande.devise) }}</span> }
            @if (l.obstacle) {
              <span class="secondaire raison">{{ i18n.t(cle('valid.obstacle.' + l.obstacle)) }}</span>
            } @else if (refus() === l.demande.id) {
              <form class="actions" (submit)="refuser($event, l.demande)">
                <input name="motif" required maxlength="200" [placeholder]="i18n.t('clients.motifRefus')" [attr.aria-label]="i18n.t('clients.motifRefus')" />
                <button type="button" (click)="refus.set(null)">{{ i18n.t('commun.fermer') }}</button>
                <button class="principal" type="submit" [disabled]="envoi()">{{ i18n.t('valid.confirmerRefus') }}</button>
              </form>
            } @else {
              <div class="actions">
                @if (refusable(l.demande)) { <button type="button" [disabled]="envoi()" (click)="refus.set(l.demande.id)">{{ i18n.t('commun.refuser') }}</button> }
                <button class="principal" type="button" [disabled]="envoi()" (click)="accorder(l.demande)">{{ i18n.t('commun.valider') }}</button>
              </div>
            }
          </section>
        } @empty { <p class="secondaire">{{ i18n.t(demandes.chargement() ? 'commun.chargement' : 'tableauBord.rienAttente') }}</p> }
      }
    </div>
  `,
  styles: `
    p { margin: 0; }
    .demande { display: flex; flex-wrap: wrap; gap: .9rem 1.25rem; align-items: center; font-size: .875rem; }
    .large { flex: 1 1 18rem; display: flex; flex-wrap: wrap; gap: .4rem .6rem; align-items: center; }
    .titre { flex-basis: 100%; font-size: 1rem; }
    .chiffre { font-size: 1.25rem; white-space: nowrap; }
    .actions { display: flex; flex-wrap: wrap; gap: .5rem; }
    .raison { max-inline-size: 16rem; }
  `,
})
export class Validations {
  protected readonly i18n = inject(TraductionService);
  protected readonly f = inject(FormatsService);
  protected readonly demandes = inject(DemandesService);
  private readonly societe = inject(SocieteService);
  private readonly session = inject(SessionService);

  protected readonly couleur = { remboursement: 'orange', plafond: 'orange', commande: 'vert', fournisseur: 'vert' };
  protected readonly envoi = signal(false);
  protected readonly erreur = signal<string | null>(null);
  protected readonly succes = signal<string | null>(null);
  /** Demande dont on saisit le motif de refus ; oubliée si l'on change de société. */
  protected readonly refus = linkedSignal<string | undefined, string | null>({ source: () => this.societe.active()?.id, computation: () => null });

  protected readonly erreurLecture = computed(() => {
    const e = this.demandes.erreur();
    return e ? this.societe.messageErreur(e) : null;
  });
  protected readonly groupes = computed(() => {
    const moi = this.session.utilisateur()?.id ?? '';
    const lignes = this.demandes.liste().map((demande) => ({ demande, obstacle: obstacle(demande, moi, (p) => this.session.aLaPermission(p)) }));
    const autres = lignes.filter((l) => l.obstacle);
    const titre = (t: CleTraduction) => t;
    return [
      { titre: titre('valid.aDecider'), lignes: lignes.filter((l) => !l.obstacle) },
      ...(autres.length ? [{ titre: titre('valid.autres'), lignes: autres }] : []),
    ];
  });

  protected cle(cle: string): CleTraduction {
    return cle as CleTraduction;
  }

  protected refusable(demande: Demande): boolean {
    return requeteRefus(demande) !== null;
  }

  protected accorder(demande: Demande): void {
    this.envoyer(demande, requeteAccord(demande), 'valid.accordee');
  }

  protected refuser(evenement: Event, demande: Demande): void {
    evenement.preventDefault();
    const requete = requeteRefus(demande);
    if (requete) this.envoyer(demande, requete, 'valid.refusee', String(new FormData(evenement.target as HTMLFormElement).get('motif')));
  }

  private envoyer(demande: Demande, requete: RequeteDecision, message: CleTraduction, motif?: string): void {
    const url = this.societe.url(requete.module, requete.chemin);
    if (!url || this.envoi()) return;
    this.envoi.set(true);
    this.erreur.set(null);
    this.succes.set(null);
    this.societe.poster(url, requete.corps, motif).subscribe({
      next: () => {
        this.envoi.set(false);
        this.refus.set(null);
        this.succes.set(`${demande.titre} : ${this.i18n.t(message)}`);
        this.demandes.recharger();
      },
      error: (e: unknown) => {
        this.envoi.set(false);
        this.erreur.set(this.societe.messageErreur(e));
        this.demandes.recharger();
      },
    });
  }
}
