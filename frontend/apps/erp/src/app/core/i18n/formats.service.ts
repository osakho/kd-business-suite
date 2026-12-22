import { Injectable, computed, inject } from '@angular/core';
import { PROFILS_DEMO } from '../auth/session.service';
import { TraductionService } from './traduction.service';

/** Traitements automatiques (ContexteSysteme côté API). */
const ACTEUR_SYSTEME = '00000000-0000-0000-0000-00000000a001';

/** Nombres, montants et dates. Heure métier : Africa/Nouakchott. Chiffres latins aussi en arabe (usage mauritanien). */
@Injectable({ providedIn: 'root' })
export class FormatsService {
  private readonly i18n = inject(TraductionService);
  private readonly locale = computed(() => ({ fr: 'fr-FR', ar: 'ar-MR-u-nu-latn', en: 'en-GB' })[this.i18n.langue()]);

  nombre(valeur: number, decimales = 2): string {
    return new Intl.NumberFormat(this.locale(), { maximumFractionDigits: decimales }).format(valeur);
  }

  signe(valeur: number): string {
    return new Intl.NumberFormat(this.locale(), { signDisplay: 'exceptZero', maximumFractionDigits: 3 }).format(valeur);
  }

  montant(valeur: number, devise: string, decimales = 2): string {
    return `${this.nombre(valeur, decimales)} ${devise}`;
  }

  date(utc: string): string {
    return new Intl.DateTimeFormat(this.locale(), { dateStyle: 'short', timeStyle: 'short', timeZone: 'Africa/Nouakchott' }).format(new Date(utc));
  }

  /** Nom d'un profil de démonstration, sinon le début de l'identifiant (l'annuaire réel arrive avec F-05). */
  acteur(id: string): string {
    if (id === ACTEUR_SYSTEME) return this.i18n.t('commun.systeme');
    return PROFILS_DEMO.find((p) => p.id === id)?.nom ?? id.slice(0, 8);
  }
}
