import { httpResource } from '@angular/common/http';
import { Component, computed, inject, linkedSignal, signal } from '@angular/core';
import { Article, COULEUR_ETAT, LigneStock, Mouvement, Site, Solde, regrouperStock } from '../../core/api/modeles';
import { Permissions } from '../../core/auth/permissions';
import { SessionService } from '../../core/auth/session.service';
import { CleTraduction } from '../../core/i18n/dictionnaires';
import { FormatsService } from '../../core/i18n/formats.service';
import { TraductionService } from '../../core/i18n/traduction.service';
import { SocieteService } from '../../core/societe/societe.service';

@Component({
  selector: 'app-stocks',
  template: `
    <div class="page">
      <h1>{{ i18n.t('menu.stocks') }}</h1>
      <div class="info">{{ i18n.t('stocks.regle') }}</div>
      @if (soldes.error() ?? articles.error(); as e) {
        <p class="erreur" role="alert">{{ societe.messageErreur(e) }}</p>
      } @else {
        <div class="tableau">
          <table>
            <thead>
              <tr>
                <th scope="col">{{ i18n.t('commun.article') }}</th>
                @for (s of listeSites(); track s.id) { <th scope="col" class="nombre">{{ s.nom }}</th> }
                <th scope="col" class="nombre">{{ i18n.t('commun.total') }}</th>
                <th scope="col">{{ i18n.t('commun.statut') }}</th>
                <th scope="col" class="nombre">{{ i18n.t('commun.valeur') }}</th>
                <th scope="col"></th>
              </tr>
            </thead>
            <tbody>
              @for (l of lignes(); track l.article.id) {
                <tr [class.choisie]="l.article.id === choisi()?.article?.id">
                  <td><strong>{{ l.article.designation }}</strong><br /><span class="secondaire">{{ l.article.sku }}</span></td>
                  @for (s of listeSites(); track s.id) { <td class="nombre">{{ f.nombre(l.parSite.get(s.id) ?? 0) }}</td> }
                  <td class="nombre"><strong>{{ f.nombre(l.total) }}</strong> {{ l.article.uniteBase }}</td>
                  <td><span class="badge {{ couleur[l.etat] }}">{{ i18n.t(cle('etat.' + l.etat)) }}</span></td>
                  <td class="nombre">{{ f.montant(l.valeur, devise(), 0) }}</td>
                  <td class="nombre"><button type="button" (click)="ouvrir(l)" [attr.aria-label]="i18n.t('stocks.mouvements') + ' : ' + l.article.designation">{{ i18n.t('stocks.mouvements') }}</button></td>
                </tr>
              } @empty {
                <tr><td [attr.colspan]="listeSites().length + 5">{{ i18n.t(soldes.isLoading() ? 'commun.chargement' : 'commun.vide') }}</td></tr>
              }
            </tbody>
          </table>
        </div>
      }

      @if (choisi(); as l) {
        <section class="carte page" id="mouvements">
          <div class="entete-carte">
            <h2>{{ i18n.t('stocks.mouvements') }} · {{ l.article.designation }}</h2>
            <button type="button" (click)="choixArticle.set(null)">{{ i18n.t('commun.fermer') }}</button>
          </div>
          @if (peutMouvementer()) {
            <form class="saisie" (submit)="enregistrer($event, l)">
              <label>{{ i18n.t('stocks.type') }}
                <select name="type">
                  @for (t of typesSaisie; track t) { <option [value]="t">{{ i18n.t(cle('mvt.' + t)) }}</option> }
                </select>
              </label>
              <label>{{ i18n.t('stocks.site') }}
                <select name="site">
                  @for (s of listeSites(); track s.id) { <option [value]="s.id" [selected]="s.id === siteLePlusFourni(l)">{{ s.nom }}</option> }
                </select>
              </label>
              <label>{{ i18n.t('stocks.quantite') }} ({{ l.article.uniteBase }})
                <input name="quantite" type="number" min="0.001" step="any" required />
              </label>
              <label class="large">{{ i18n.t('stocks.motif') }} <input name="motif" required maxlength="200" /></label>
              <button class="principal" type="submit" [disabled]="envoi()">{{ i18n.t('stocks.enregistrer') }}</button>
            </form>
          }
          @if (erreur(); as e) { <p class="erreur" role="alert">{{ e }}</p> }
          @if (succes()) { <p class="succes" role="status">{{ i18n.t('stocks.enregistre') }}</p> }
          <div class="tableau">
            <table>
              <thead>
                <tr>
                  <th scope="col">{{ i18n.t('stocks.date') }}</th>
                  <th scope="col">{{ i18n.t('stocks.type') }}</th>
                  <th scope="col">{{ i18n.t('stocks.site') }}</th>
                  <th scope="col" class="nombre">{{ i18n.t('stocks.quantite') }}</th>
                  <th scope="col" class="nombre">{{ i18n.t('stocks.solde') }}</th>
                  <th scope="col">{{ i18n.t('stocks.acteur') }}</th>
                  <th scope="col">{{ i18n.t('stocks.motif') }}</th>
                </tr>
              </thead>
              <tbody>
                @for (m of listeMouvements(); track m.id) {
                  <tr>
                    <td>{{ f.date(m.dateUtc) }}</td>
                    <td>{{ i18n.t(cle('mvt.' + m.type)) }}</td>
                    <td>{{ nomSite(m.siteId) }}</td>
                    <td class="nombre" [class.sortie]="m.quantite < 0"><strong dir="ltr">{{ f.signe(m.quantite) }}</strong></td>
                    <td class="nombre">{{ f.nombre(m.soldeApres) }}</td>
                    <td>{{ f.acteur(m.acteurId) }}</td>
                    <td>{{ m.motif }}
                      @if (m.documentReference && m.documentType !== 'Reception') { <br /><span class="secondaire">{{ m.documentReference }}</span> }
                    </td>
                  </tr>
                } @empty {
                  <tr><td colspan="7">{{ i18n.t(mouvements.isLoading() ? 'commun.chargement' : 'commun.vide') }}</td></tr>
                }
              </tbody>
            </table>
          </div>
        </section>
      }
    </div>
  `,
  styles: `
    tr.choisie td { background: var(--kd-bleu-doux); }
    .sortie { color: var(--kd-erreur); }
    .saisie { display: flex; flex-wrap: wrap; gap: .75rem; align-items: end; }
    .saisie label { display: grid; gap: .3rem; font-size: .8rem; color: var(--kd-texte-secondaire); }
    .saisie .large { flex: 1 1 14rem; }
  `,
})
export class Stocks {
  protected readonly i18n = inject(TraductionService);
  protected readonly f = inject(FormatsService);
  protected readonly societe = inject(SocieteService);
  private readonly session = inject(SessionService);

  protected readonly couleur = COULEUR_ETAT;
  /** Ventes, achats et transferts ont leur propre parcours : ils ne se saisissent pas ici. */
  protected readonly typesSaisie = ['Casse', 'ConsommationInterne', 'RetourClient'];

  protected readonly articles = httpResource<Article[]>(() => this.societe.url('catalogue', 'articles'));
  protected readonly soldes = httpResource<Solde[]>(() => this.societe.url('stocks', 'soldes'));
  private readonly sites = httpResource<Site[]>(() => this.societe.url('organisation', 'sites'));
  protected readonly listeSites = computed(() => (this.sites.hasValue() ? this.sites.value() : []));
  protected readonly lignes = computed(() => (this.articles.hasValue() && this.soldes.hasValue() ? regrouperStock(this.articles.value(), this.soldes.value()) : []));
  protected readonly devise = computed(() => this.societe.active()?.deviseParDefaut ?? '');

  /** Revient à « aucun » quand la société change. */
  protected readonly choixArticle = linkedSignal<string | undefined, string | null>({ source: () => this.societe.active()?.id, computation: () => null });
  protected readonly choisi = computed(() => this.lignes().find((l) => l.article.id === this.choixArticle()));
  protected readonly mouvements = httpResource<Mouvement[]>(() => {
    const id = this.choixArticle();
    return id ? this.societe.url('stocks', `articles/${id}/mouvements`) : undefined;
  });
  protected readonly listeMouvements = computed(() => (this.mouvements.hasValue() ? this.mouvements.value() : []));

  protected readonly peutMouvementer = computed(() => this.session.aLaPermission(Permissions.stocksMouvementer));
  protected readonly envoi = signal(false);
  protected readonly erreur = signal<string | null>(null);
  protected readonly succes = signal(false);

  protected cle(cle: string): CleTraduction {
    return cle as CleTraduction;
  }

  protected nomSite(id: string): string {
    return this.listeSites().find((s) => s.id === id)?.nom ?? '';
  }

  /** Site proposé par défaut : celui qui détient le plus de cet article. */
  protected siteLePlusFourni(ligne: LigneStock): string | undefined {
    return [...ligne.parSite].sort((a, b) => b[1] - a[1]).at(0)?.[0];
  }

  protected ouvrir(ligne: LigneStock): void {
    this.choixArticle.set(ligne.article.id);
    this.erreur.set(null);
    this.succes.set(false);
    setTimeout(() => document.getElementById('mouvements')?.scrollIntoView({ behavior: 'smooth', block: 'start' }));
  }

  protected enregistrer(evenement: Event, ligne: LigneStock): void {
    evenement.preventDefault();
    const formulaire = evenement.target as HTMLFormElement;
    const saisie = new FormData(formulaire);
    const url = this.societe.url('stocks', 'mouvements');
    if (!url || this.envoi()) return;

    this.envoi.set(true);
    this.erreur.set(null);
    this.succes.set(false);
    const corps = { articleId: ligne.article.id, siteId: saisie.get('site'), type: saisie.get('type'), quantite: Number(saisie.get('quantite')) };
    this.societe.poster(url, corps, String(saisie.get('motif'))).subscribe({
      next: () => {
        this.envoi.set(false);
        this.succes.set(true);
        // Le type et le site choisis restent en place pour la saisie suivante.
        for (const nom of ['quantite', 'motif']) (formulaire.elements.namedItem(nom) as HTMLInputElement).value = '';
        this.soldes.reload();
        this.mouvements.reload();
      },
      error: (e: unknown) => {
        this.envoi.set(false);
        this.erreur.set(this.societe.messageErreur(e));
      },
    });
  }
}
