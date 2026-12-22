import { httpResource } from '@angular/common/http';
import { Component, inject } from '@angular/core';
import { Site } from '../../core/api/modeles';
import { CleTraduction } from '../../core/i18n/dictionnaires';
import { TraductionService } from '../../core/i18n/traduction.service';
import { SocieteService } from '../../core/societe/societe.service';

@Component({
  selector: 'app-organisation',
  template: `
    <div class="page">
      <h1>{{ i18n.t('menu.organisation') }}</h1>
      <h2>{{ i18n.t('organisation.sites') }} · {{ societe.active()?.raisonSociale }}</h2>
      @if (sites.error(); as e) {
        <p class="erreur" role="alert">{{ societe.messageErreur(e) }}</p>
      } @else if (sites.hasValue()) {
        <div class="sites">
          @for (s of sites.value(); track s.id) {
            <section class="carte">
              <span class="badge bleu">{{ i18n.t(cle(s.type)) }}</span>
              <h2>{{ s.nom }}</h2>
              <span class="secondaire">{{ s.adresse }}</span>
            </section>
          }
        </div>
      }
    </div>
  `,
  styles: `
    .sites { display: grid; grid-template-columns: repeat(auto-fill, minmax(15rem, 1fr)); gap: .9rem; }
    .carte { display: grid; gap: .5rem; justify-items: start; }
  `,
})
export class Organisation {
  protected readonly i18n = inject(TraductionService);
  protected readonly societe = inject(SocieteService);
  protected readonly sites = httpResource<Site[]>(() => this.societe.url('organisation', 'sites'));

  protected cle(type: string): CleTraduction {
    return `site.${type}` as CleTraduction;
  }
}
