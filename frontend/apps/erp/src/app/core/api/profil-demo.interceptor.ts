import { HttpInterceptorFn } from '@angular/common/http';
import { inject } from '@angular/core';
import { SessionService } from '../auth/session.service';

/** Mode démonstration : annonce le profil choisi. L'API n'en tient compte que si « Demo:Actif » est réglé (Development seulement). */
export const profilDemoInterceptor: HttpInterceptorFn = (requete, suivant) => {
  const role = inject(SessionService).utilisateur()?.role;
  return suivant(role && requete.url.startsWith('/api/') ? requete.clone({ setHeaders: { 'X-Demo-Profil': role } }) : requete);
};
