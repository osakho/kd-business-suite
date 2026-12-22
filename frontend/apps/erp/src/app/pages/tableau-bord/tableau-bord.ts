import { httpResource } from '@angular/common/http';
import { Component, computed, inject } from '@angular/core';
import { RouterLink } from '@angular/router';
import { Article, BonCommande, COULEUR_ETAT, Client, DemandeRemboursement, Fournisseur, Solde, regrouperStock } from '../../core/api/modeles';
import { Permissions } from '../../core/auth/permissions';
import { SessionService } from '../../core/auth/session.service';
import { CleTraduction } from '../../core/i18n/dictionnaires';
import { FormatsService } from '../../core/i18n/formats.service';
import { TraductionService } from '../../core/i18n/traduction.service';
import { SocieteService } from '../../core/societe/societe.service';

/** Indicateurs calculés depuis les données réelles de l'API ; chaque bloc n'apparaît qu'avec la permission correspondante. */
@Component({
  selector: 'app-tableau-bord',
  imports: [RouterLink],
  template: `
    <div class="page">
      <h1>{{ i18n.t('tableauBord.bienvenue') }}, {{ session.utilisateur()?.nom }}</h1>
      <div class="indicateurs">
        @if (articles.hasValue()) {
          <section class="carte">
            <span class="secondaire">{{ i18n.t('tableauBord.articles') }}</span>
            <span class="chiffre">{{ f.nombre(articles.value().length) }}</span>
          </section>
        }
        @if (articles.hasValue() && soldes.hasValue()) {
          <section class="carte">
            <span class="secondaire">{{ i18n.t('tableauBord.valeurStock') }}</span>
            <span class="chiffre">{{ f.montant(valeurStock(), devise(), 0) }}</span>
            <span class="secondaire">{{ i18n.t('tableauBord.valeurNote') }}</span>
          </section>
          <section class="carte">
            <span class="secondaire">{{ i18n.t('tableauBord.sousSeuil') }}</span>
            <span class="chiffre" [class.rouge]="alertes().length">{{ alertes().length }}</span>
          </section>
        }
        @if (bons.hasValue()) {
          <section class="carte">
            <span class="secondaire">{{ i18n.t('tableauBord.engage') }}</span>
            <span class="chiffre">{{ f.montant(engage(), devise(), 0) }}</span>
            <span class="secondaire">{{ i18n.t('tableauBord.engageNote') }}</span>
          </section>
        }
      </div>
      <div class="colonnes">
        @if (articles.hasValue() && soldes.hasValue()) {
          <section class="carte">
            <div class="entete-carte"><h2>{{ i18n.t('tableauBord.alertes') }}</h2><a routerLink="/stocks">{{ i18n.t('commun.toutVoir') }}</a></div>
            @for (l of alertes(); track l.article.id) {
              <div class="ligne">
                <span class="badge {{ couleur[l.etat] }}">{{ i18n.t(cle(l.etat)) }}</span>
                <div>
                  <strong>{{ l.article.designation }}</strong><br />
                  <span class="secondaire">{{ f.nombre(l.total) }} {{ l.article.uniteBase }} · {{ i18n.t('articles.seuilAlerte') }} {{ f.nombre(l.article.seuilAlerte ?? 0) }}</span>
                </div>
              </div>
            } @empty { <p class="secondaire">{{ i18n.t('tableauBord.aucuneAlerte') }}</p> }
          </section>
        }
        @if (bons.hasValue() || clients.hasValue()) {
          <section class="carte">
            <h2>{{ i18n.t('tableauBord.attente') }}</h2>
            @for (b of attente(); track b.id) {
              <div class="ligne">
                <div class="large"><a [routerLink]="b.lien">{{ b.titre }}</a><br /><span class="secondaire">{{ b.detail }}</span></div>
                <strong class="montant">{{ b.montant }}</strong>
              </div>
            } @empty { <p class="secondaire">{{ i18n.t('tableauBord.rienAttente') }}</p> }
          </section>
        }
      </div>
      <p class="secondaire">{{ i18n.t('tableauBord.suite') }}</p>
    </div>
  `,
  styles: `
    .indicateurs { display: grid; grid-template-columns: repeat(auto-fit, minmax(13rem, 1fr)); gap: .9rem; }
    .indicateurs .carte { display: flex; flex-direction: column; gap: .4rem; }
    .chiffre { font-size: 1.5rem; }
    .chiffre.rouge { color: var(--kd-erreur); }
    .colonnes { display: grid; grid-template-columns: repeat(auto-fit, minmax(min(24rem, 100%), 1fr)); gap: 1.25rem; align-items: start; }
    .ligne { display: flex; gap: .75rem; align-items: flex-start; padding-block: .7rem; border-block-start: 1px solid var(--kd-bordure); font-size: .875rem; margin-block-start: .7rem; }
    .ligne + .ligne { margin-block-start: 0; }
    .large { flex: 1; min-inline-size: 0; }
    .montant { white-space: nowrap; }
  `,
})
export class TableauBord {
  protected readonly i18n = inject(TraductionService);
  protected readonly session = inject(SessionService);
  protected readonly f = inject(FormatsService);
  private readonly societe = inject(SocieteService);
  protected readonly couleur = COULEUR_ETAT;

  protected readonly articles = httpResource<Article[]>(() => this.societe.url('catalogue', 'articles', Permissions.catalogueLire));
  protected readonly soldes = httpResource<Solde[]>(() => this.societe.url('stocks', 'soldes', Permissions.stocksLire));
  protected readonly bons = httpResource<BonCommande[]>(() => this.societe.url('achats', 'bons-commande', Permissions.achatsLire));
  protected readonly fournisseurs = httpResource<Fournisseur[]>(() => this.societe.url('achats', 'fournisseurs', Permissions.achatsLire));

  protected readonly clients = httpResource<Client[]>(() => this.societe.url('ventes', 'clients', Permissions.clientsLire));
  private readonly remboursements = httpResource<DemandeRemboursement[]>(() => this.societe.url('ventes', 'remboursements-provision?statut=EnAttente', Permissions.provisionsLire));

  protected readonly devise = computed(() => this.societe.active()?.deviseParDefaut ?? '');
  private readonly stock = computed(() => (this.articles.hasValue() && this.soldes.hasValue() ? regrouperStock(this.articles.value(), this.soldes.value()) : []));
  protected readonly valeurStock = computed(() => this.stock().reduce((t, l) => t + l.valeur, 0));
  protected readonly alertes = computed(() => this.stock().filter((l) => l.etat !== 'normal'));
  protected readonly engage = computed(() =>
    (this.bons.hasValue() ? this.bons.value() : []).filter((b) => b.statut === 'Valide' || b.statut === 'PartiellementRecu').reduce((t, b) => t + b.total, 0),
  );
  protected readonly attente = computed(() => {
    const bons = this.bons.hasValue() ? this.bons.value() : [];
    const fournisseurs = this.fournisseurs.hasValue() ? this.fournisseurs.value() : [];
    const clients = this.clients.hasValue() ? this.clients.value() : [];
    const remboursements = this.remboursements.hasValue() ? this.remboursements.value() : [];
    return [
      ...remboursements.map((r) => ({
        id: r.id, lien: '/clients', titre: clients.find((c) => c.id === r.clientId)?.nom ?? '', detail: `${this.i18n.t('prov.Remboursement')} · ${r.motif}`, montant: this.f.montant(r.montant, r.devise),
      })),
      ...clients.filter((c) => c.plafondPropose !== null).map((c) => ({
        id: c.id, lien: '/clients', titre: c.nom, detail: this.i18n.t('clients.plafond'), montant: this.f.montant(c.plafondPropose!, c.devise),
      })),
      ...bons.filter((b) => b.statut === 'EnAttenteValidation').map((b) => ({
        id: b.id, lien: '/achats', titre: b.numero, detail: fournisseurs.find((x) => x.id === b.fournisseurId)?.raisonSociale ?? '', montant: this.f.montant(b.total, b.devise),
      })),
      ...fournisseurs.filter((x) => x.statut === 'EnAttenteValidation').map((x) => ({ id: x.id, lien: '/achats', titre: x.raisonSociale, detail: this.i18n.t('achats.fournisseur'), montant: '' })),
    ];
  });

  protected cle(etat: string): CleTraduction {
    return `etat.${etat}` as CleTraduction;
  }
}
