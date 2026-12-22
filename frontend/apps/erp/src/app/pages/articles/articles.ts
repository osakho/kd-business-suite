import { httpResource } from '@angular/common/http';
import { Component, computed, inject, signal } from '@angular/core';
import { Article } from '../../core/api/modeles';
import { FormatsService } from '../../core/i18n/formats.service';
import { TraductionService } from '../../core/i18n/traduction.service';
import { SocieteService } from '../../core/societe/societe.service';

@Component({
  selector: 'app-articles',
  template: `
    <div class="page">
      <h1>{{ i18n.t('menu.articles') }}</h1>
      <input type="search" [placeholder]="i18n.t('commun.rechercher')" [attr.aria-label]="i18n.t('commun.rechercher')" (input)="recherche.set($any($event.target).value)" />
      @if (articles.error(); as e) {
        <p class="erreur" role="alert">{{ societe.messageErreur(e) }}</p>
      } @else {
        <div class="tableau">
          <table>
            <thead>
              <tr>
                <th scope="col">SKU</th>
                <th scope="col">{{ i18n.t('commun.article') }}</th>
                <th scope="col">{{ i18n.t('articles.unite') }}</th>
                <th scope="col" class="nombre">{{ i18n.t('articles.prixDetail') }}</th>
                <th scope="col" class="nombre">{{ i18n.t('articles.seuilAlerte') }}</th>
                <th scope="col" class="nombre">{{ i18n.t('articles.seuilCritique') }}</th>
              </tr>
            </thead>
            <tbody>
              @for (a of filtres(); track a.id) {
                <tr>
                  <td class="secondaire">{{ a.sku }}</td>
                  <td><strong>{{ a.designation }}</strong></td>
                  <td>{{ a.uniteBase }}</td>
                  <td class="nombre"><strong>{{ prixDetail(a) }}</strong></td>
                  <td class="nombre">{{ a.seuilAlerte === null ? '–' : f.nombre(a.seuilAlerte) }}</td>
                  <td class="nombre">{{ a.seuilCritique === null ? '–' : f.nombre(a.seuilCritique) }}</td>
                </tr>
              } @empty {
                <tr><td colspan="6">{{ i18n.t(articles.isLoading() ? 'commun.chargement' : 'commun.vide') }}</td></tr>
              }
            </tbody>
          </table>
        </div>
      }
    </div>
  `,
})
export class Articles {
  protected readonly i18n = inject(TraductionService);
  protected readonly f = inject(FormatsService);
  protected readonly societe = inject(SocieteService);
  protected readonly recherche = signal('');
  protected readonly articles = httpResource<Article[]>(() => this.societe.url('catalogue', 'articles'));
  protected readonly filtres = computed(() => {
    const q = this.recherche().trim().toLowerCase();
    return (this.articles.hasValue() ? this.articles.value() : []).filter((a) => `${a.sku} ${a.designation}`.toLowerCase().includes(q));
  });

  protected prixDetail(a: Article): string {
    const prix = a.prixEnVigueur.find((p) => p.type === 'VenteDetail');
    return prix ? this.f.montant(prix.valeur, prix.devise) : '–';
  }
}
