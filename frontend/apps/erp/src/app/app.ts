import { Component, inject } from '@angular/core';
import { RouterOutlet } from '@angular/router';
import { TraductionService } from './core/i18n/traduction.service';
import { ThemeService } from './core/theme/theme.service';

@Component({
  imports: [RouterOutlet],
  selector: 'app-root',
  template: '<router-outlet />',
})
export class App {
  // Instanciés dès le démarrage : appliquent langue/direction et thème au document.
  protected readonly i18n = inject(TraductionService);
  protected readonly theme = inject(ThemeService);
}
