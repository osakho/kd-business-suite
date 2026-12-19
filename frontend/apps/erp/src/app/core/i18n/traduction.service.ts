import { DOCUMENT, Injectable, computed, effect, inject, signal } from '@angular/core';
import { CleTraduction, DICTIONNAIRES, LANGUES, Langue } from './dictionnaires';

/**
 * Traduction à l'exécution (FR par défaut, AR en RTL, EN). Choix volontaire d'un service à base de signals
 * plutôt que @angular/localize (une compilation par langue) : l'utilisateur change de langue sans recharger.
 */
@Injectable({ providedIn: 'root' })
export class TraductionService {
  private readonly document = inject(DOCUMENT);
  readonly langue = signal<Langue>((localStorage.getItem('kd.langue') as Langue | null) ?? 'fr');
  readonly estRtl = computed(() => LANGUES.find((l) => l.code === this.langue())!.rtl);
  private readonly dictionnaire = computed(() => DICTIONNAIRES[this.langue()]);

  constructor() {
    effect(() => {
      const racine = this.document.documentElement;
      racine.lang = this.langue();
      racine.dir = this.estRtl() ? 'rtl' : 'ltr';
      localStorage.setItem('kd.langue', this.langue());
    });
  }

  t(cle: CleTraduction): string {
    return this.dictionnaire()[cle];
  }

  changer(langue: Langue): void {
    this.langue.set(langue);
  }
}
