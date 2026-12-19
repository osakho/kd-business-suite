import { DOCUMENT, Injectable, effect, inject, signal } from '@angular/core';

export type Theme = 'clair' | 'sombre';

@Injectable({ providedIn: 'root' })
export class ThemeService {
  private readonly document = inject(DOCUMENT);
  readonly theme = signal<Theme>((localStorage.getItem('kd.theme') as Theme | null) ?? 'clair');

  constructor() {
    effect(() => {
      this.document.documentElement.dataset['theme'] = this.theme();
      localStorage.setItem('kd.theme', this.theme());
    });
  }

  basculer(): void {
    this.theme.update((t) => (t === 'clair' ? 'sombre' : 'clair'));
  }
}
