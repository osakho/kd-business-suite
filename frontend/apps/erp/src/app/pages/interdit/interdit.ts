import { Component, inject } from '@angular/core';
import { TraductionService } from '../../core/i18n/traduction.service';

@Component({
  selector: 'app-interdit',
  template: `<h1>{{ i18n.t('interdit.titre') }}</h1><p>{{ i18n.t('interdit.texte') }}</p>`,
})
export class Interdit {
  protected readonly i18n = inject(TraductionService);
}
