import { HttpClient, HttpErrorResponse, httpResource } from '@angular/common/http';
import { Injectable, computed, inject, signal } from '@angular/core';
import { Observable } from 'rxjs';
import { SessionService } from '../auth/session.service';
import { Societe } from '../api/modeles';
import { TraductionService } from '../i18n/traduction.service';

/** Société affichée : toutes les lectures et écritures des écrans passent par elle (RM-003, contrôlé par l'API). */
@Injectable({ providedIn: 'root' })
export class SocieteService {
  private readonly http = inject(HttpClient);
  private readonly session = inject(SessionService);
  private readonly i18n = inject(TraductionService);
  private readonly choix = signal<string | null>(null);

  readonly societes = httpResource<Societe[]>(() => (this.session.estConnecte() && this.session.utilisateur() ? '/api/v1/organisation/societes' : undefined));
  readonly liste = computed(() => (this.societes.hasValue() ? this.societes.value() : []));
  readonly active = computed(() => this.liste().find((s) => s.id === this.choix()) ?? this.liste().find((s) => s.code === 'KDM') ?? this.liste().at(0));

  choisir(id: string): void {
    this.choix.set(id);
  }

  /** Adresse d'une ressource de la société active, ou undefined tant qu'aucune n'est choisie ou sans la permission requise. */
  url(module: string, chemin: string, permission?: string): string | undefined {
    const societe = this.active();
    return societe && (!permission || this.session.aLaPermission(permission)) ? `/api/v1/${module}/societes/${societe.id}/${chemin}` : undefined;
  }

  poster(url: string, corps: unknown, motif?: string, methode: 'POST' | 'PUT' = 'POST'): Observable<unknown> {
    return this.http.request(methode, url, { body: corps, headers: motif ? { 'X-Motif': encodeURIComponent(motif) } : {} });
  }

  /** Message lisible : l'API renvoie la règle métier en clair dans le titre du ProblemDetails. */
  messageErreur(erreur: unknown): string {
    if (!(erreur instanceof HttpErrorResponse)) return String(erreur);
    if (erreur.status === 401) return this.i18n.t('erreur.nonConnecte');
    if (erreur.status === 0 || erreur.status >= 502) return this.i18n.t('erreur.injoignable');
    const probleme = erreur.error as { title?: string; regle?: string } | null;
    return probleme?.title ? (probleme.regle ? `${probleme.title} (${probleme.regle})` : probleme.title) : `HTTP ${erreur.status}`;
  }
}
