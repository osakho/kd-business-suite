import { HttpClient, httpResource } from '@angular/common/http';
import { Component, computed, inject, input, output, signal } from '@angular/core';
import { COULEUR_STATUT, Client, ControleCredit, DemandeRemboursement, Provision } from '../../core/api/modeles';
import { Permissions } from '../../core/auth/permissions';
import { SessionService } from '../../core/auth/session.service';
import { CleTraduction } from '../../core/i18n/dictionnaires';
import { FormatsService } from '../../core/i18n/formats.service';
import { TraductionService } from '../../core/i18n/traduction.service';
import { SocieteService } from '../../core/societe/societe.service';
import { Operation, REQUETES, operationsPour } from './operations';

/** Fiche d'un client : crédit (RM-501), provision (RM-502, RM-503) et remboursements (RM-504). */
@Component({
  selector: 'app-fiche-client',
  template: `
    <section class="carte page">
      <div class="entete-carte">
        <h2>{{ client().nom }} · {{ client().code }}</h2>
        <button type="button" (click)="ferme.emit()">{{ i18n.t('commun.fermer') }}</button>
      </div>
      @if (client().bloque) { <p class="erreur">{{ i18n.t('etat.bloque') }} : {{ client().motifBlocage }}</p> }

      <div class="blocs">
        <div class="bloc">
          <span class="secondaire">{{ i18n.t('clients.provision') }}</span>
          <span class="chiffre">{{ provision.hasValue() ? f.montant(provision.value().solde, client().devise) : '…' }}</span>
          <span class="secondaire">{{ i18n.t('clients.provisionNote') }}</span>
        </div>
        <div class="bloc">
          <span class="secondaire">{{ i18n.t('clients.plafond') }}</span>
          <span class="chiffre">{{ f.montant(client().plafondCredit, client().devise) }}</span>
          @if (client().plafondPropose; as propose) {
            <span><span class="badge orange">{{ i18n.t('clients.hausse') }}</span> <strong>{{ f.montant(propose, client().devise) }}</strong></span>
            <span class="secondaire">{{ i18n.t('clients.demandeePar') }} {{ f.acteur(client().plafondProposeParId ?? '') }}</span>
            @if (peut(droits.clientsValiderPlafond)) {
              <button class="principal" type="button" [disabled]="envoi()" (click)="validerPlafond()">{{ i18n.t('commun.valider') }}</button>
            }
          }
        </div>
        <form class="bloc" (submit)="simuler($event)">
          <label for="simulation" class="secondaire">{{ i18n.t('clients.simuler') }}</label>
          <div class="rang">
            <input id="simulation" name="montant" type="number" min="0.01" step="0.01" required [placeholder]="client().devise" />
            <button type="submit">OK</button>
          </div>
          @if (controle(); as c) { <p [class]="c.accorde ? 'succes' : 'erreur'" role="status">{{ c.message }}</p> }
          <span class="secondaire">{{ i18n.t('clients.encoursNote') }}</span>
        </form>
      </div>

      @if (operations().length) {
        <form class="saisie" (submit)="executer($event)">
          <label>{{ i18n.t('clients.operation') }}
            <select name="operation" (change)="choix.set($any($event.target).value)">
              @for (o of operations(); track o) { <option [value]="o" [selected]="o === operation()">{{ i18n.t(cle('op.' + o)) }}</option> }
            </select>
          </label>
          @if (requetes[operation()].montant) {
            <label>{{ i18n.t('commun.montant') }} ({{ client().devise }}) <input name="montant" type="number" [min]="operation() === 'plafond' ? 0 : 0.01" step="0.01" required /></label>
          }
          @if (operation() === 'depot') {
            <label>{{ i18n.t('clients.reference') }} <input name="reference" required maxlength="60" /></label>
          }
          <label class="large">{{ i18n.t('stocks.motif') }} <input name="motif" required maxlength="200" /></label>
          <button class="principal" type="submit" [disabled]="envoi()">{{ i18n.t('commun.enregistrer') }}</button>
        </form>
      }
      @if (erreur(); as e) { <p class="erreur" role="alert">{{ e }}</p> }
      @if (succes()) { <p class="succes" role="status">{{ i18n.t('commun.fait') }}</p> }

      @if (demandesClient().length) {
        <h2>{{ i18n.t('clients.remboursements') }}</h2>
        @for (d of demandesClient(); track d.id) {
          <form class="demande" (submit)="refuser($event, d)">
            <div class="large">
              <strong>{{ f.montant(d.montant, d.devise) }}</strong> · {{ d.motif }}
              <span class="badge {{ couleur[d.statut] }}">{{ i18n.t(cle('statut.' + d.statut)) }}</span>
              @if (d.exigePdg) { <span class="badge bleu">{{ i18n.t('clients.reservePdg') }}</span> }
              <br /><span class="secondaire">{{ i18n.t('clients.demandeePar') }} {{ f.acteur(d.demandeParId) }}@if (d.motifRefus) { · {{ i18n.t('clients.motifRefus') }} : {{ d.motifRefus }} }</span>
            </div>
            @if (d.statut === 'EnAttente' && peut(droits.provisionsValiderRemboursement)) {
              <input name="motif" required maxlength="200" [placeholder]="i18n.t('clients.motifRefus')" [attr.aria-label]="i18n.t('clients.motifRefus')" />
              <button type="submit" [disabled]="envoi()">{{ i18n.t('commun.refuser') }}</button>
              <button class="principal" type="button" [disabled]="envoi() || (d.exigePdg && !peut(droits.provisionsValiderRemboursementMajeur))" (click)="decider(d, true)">{{ i18n.t('commun.valider') }}</button>
            }
          </form>
        }
      }

      <h2>{{ i18n.t('clients.historique') }}</h2>
      @if (provision.error(); as e) { <p class="erreur" role="alert">{{ societe.messageErreur(e) }}</p> }
      <div class="tableau">
        <table>
          <thead>
            <tr>
              <th scope="col">{{ i18n.t('stocks.date') }}</th>
              <th scope="col">{{ i18n.t('clients.operation') }}</th>
              <th scope="col" class="nombre">{{ i18n.t('commun.montant') }}</th>
              <th scope="col" class="nombre">{{ i18n.t('stocks.solde') }}</th>
              <th scope="col">{{ i18n.t('stocks.acteur') }}</th>
              <th scope="col">{{ i18n.t('stocks.motif') }}</th>
            </tr>
          </thead>
          <tbody>
            @for (m of mouvements(); track m.id) {
              <tr>
                <td>{{ f.date(m.dateUtc) }}</td>
                <td>{{ i18n.t(cle('prov.' + m.type)) }}</td>
                <td class="nombre" [class.sortie]="m.montant < 0"><strong dir="ltr">{{ f.signe(m.montant) }}</strong></td>
                <td class="nombre">{{ f.montant(m.soldeApres, client().devise) }}</td>
                <td>{{ f.acteur(m.acteurId) }}</td>
                <td>{{ m.motif }}@if (m.documentReference && m.documentType !== 'DemandeRemboursement') { <br /><span class="secondaire">{{ m.documentReference }}</span> }</td>
              </tr>
            } @empty {
              <tr><td colspan="6">{{ i18n.t(provision.isLoading() ? 'commun.chargement' : 'commun.vide') }}</td></tr>
            }
          </tbody>
        </table>
      </div>
    </section>
  `,
  styles: `
    :host { display: block; }
    p { margin: 0; }
    .blocs { display: grid; grid-template-columns: repeat(auto-fit, minmax(15rem, 1fr)); gap: .9rem; }
    .bloc { display: flex; flex-direction: column; gap: .45rem; padding: .9rem; background: var(--kd-surface-2); border-radius: .6rem; font-size: .875rem; }
    .bloc button.principal { align-self: start; }
    .chiffre { font-size: 1.4rem; }
    .rang { display: flex; gap: .5rem; }
    .rang input { flex: 1; min-inline-size: 0; }
    .demande { display: flex; flex-wrap: wrap; gap: .6rem; align-items: center; padding-block: .7rem; border-block-start: 1px solid var(--kd-bordure); font-size: .875rem; }
    .demande .large { flex: 1 1 18rem; }
  `,
})
export class FicheClient {
  readonly client = input.required<Client>();
  readonly modifie = output();
  readonly ferme = output();

  protected readonly i18n = inject(TraductionService);
  protected readonly f = inject(FormatsService);
  protected readonly societe = inject(SocieteService);
  private readonly session = inject(SessionService);
  private readonly http = inject(HttpClient);

  protected readonly droits = Permissions;
  protected readonly couleur = COULEUR_STATUT;
  protected readonly requetes = REQUETES;

  protected readonly provision = httpResource<Provision>(() => this.societe.url('ventes', `clients/${this.client().id}/provision`, Permissions.provisionsLire));
  protected readonly mouvements = computed(() => (this.provision.hasValue() ? this.provision.value().mouvements : []));
  private readonly demandes = httpResource<DemandeRemboursement[]>(() => this.societe.url('ventes', 'remboursements-provision', Permissions.provisionsLire));
  protected readonly demandesClient = computed(() => (this.demandes.hasValue() ? this.demandes.value() : []).filter((d) => d.clientId === this.client().id));

  protected readonly operations = computed(() => operationsPour((p) => this.session.aLaPermission(p), this.client().bloque));
  protected readonly choix = signal<Operation | null>(null);
  /** L'opération choisie peut disparaître (« Bloquer » une fois le client bloqué) : on retombe sur la première. */
  protected readonly operation = computed(() => this.operations().find((o) => o === this.choix()) ?? this.operations()[0]);

  protected readonly controle = signal<ControleCredit | null>(null);
  protected readonly envoi = signal(false);
  protected readonly erreur = signal<string | null>(null);
  protected readonly succes = signal(false);

  protected peut(permission: string): boolean {
    return this.session.aLaPermission(permission);
  }

  protected cle(cle: string): CleTraduction {
    return cle as CleTraduction;
  }

  protected simuler(evenement: Event): void {
    evenement.preventDefault();
    const montant = String(new FormData(evenement.target as HTMLFormElement).get('montant'));
    const url = this.societe.url('ventes', `clients/${this.client().id}/controle-credit`);
    if (!url) return;
    this.erreur.set(null);
    this.http.get<ControleCredit>(url, { params: { montant } }).subscribe({
      next: (c) => this.controle.set(c),
      error: (e: unknown) => this.erreur.set(this.societe.messageErreur(e)),
    });
  }

  protected executer(evenement: Event): void {
    evenement.preventDefault();
    const formulaire = evenement.target as HTMLFormElement;
    const saisie = new FormData(formulaire);
    const operation = this.operation();
    const requete = REQUETES[operation];
    const montant = Number(saisie.get('montant'));
    const corps = operation === 'plafond' ? { plafondCredit: montant } : requete.montant ? { montant, reference: saisie.get('reference') ?? undefined } : {};
    this.envoyer(`clients/${this.client().id}/${requete.chemin}`, corps, String(saisie.get('motif')), requete.methode, () => {
      for (const champ of formulaire.querySelectorAll('input')) champ.value = '';
    });
  }

  protected validerPlafond(): void {
    this.envoyer(`clients/${this.client().id}/plafond/validation`, {});
  }

  protected decider(demande: DemandeRemboursement, valider: boolean, motif?: string): void {
    this.envoyer(`remboursements-provision/${demande.id}/decision`, { valider }, motif);
  }

  protected refuser(evenement: Event, demande: DemandeRemboursement): void {
    evenement.preventDefault();
    this.decider(demande, false, String(new FormData(evenement.target as HTMLFormElement).get('motif')));
  }

  private envoyer(chemin: string, corps: unknown, motif?: string, methode: 'POST' | 'PUT' = 'POST', ensuite?: () => void): void {
    const url = this.societe.url('ventes', chemin);
    if (!url || this.envoi()) return;
    this.envoi.set(true);
    this.erreur.set(null);
    this.succes.set(false);
    this.controle.set(null);
    this.societe.poster(url, corps, motif, methode).subscribe({
      next: () => {
        this.envoi.set(false);
        this.succes.set(true);
        ensuite?.();
        this.provision.reload();
        this.demandes.reload();
        this.modifie.emit();
      },
      error: (e: unknown) => {
        this.envoi.set(false);
        this.erreur.set(this.societe.messageErreur(e));
      },
    });
  }
}
