import { Component, inject } from '@angular/core';
import { SessionService } from '../../core/auth/session.service';
import { TraductionService } from '../../core/i18n/traduction.service';

@Component({
  selector: 'app-tableau-bord',
  template: `
    <h1>{{ i18n.t('tableauBord.bienvenue') }}, {{ session.utilisateur()?.nom }}</h1>
    <p>{{ i18n.t('tableauBord.phase') }}</p>
  `,
})
export class TableauBord {
  protected readonly i18n = inject(TraductionService);
  protected readonly session = inject(SessionService);
}
