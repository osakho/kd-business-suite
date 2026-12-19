import { inject } from '@angular/core';
import { CanActivateFn, Router } from '@angular/router';
import { SessionService } from './session.service';

/** Garde de route : connecté ET titulaire de la permission, sinon redirection. */
export function exigerPermission(code: string): CanActivateFn {
  return () => {
    const session = inject(SessionService);
    const router = inject(Router);
    if (!session.estConnecte()) {
      return router.parseUrl('/connexion');
    }
    return session.aLaPermission(code) ? true : router.parseUrl('/interdit');
  };
}

export const exigerConnexion: CanActivateFn = () =>
  inject(SessionService).estConnecte() ? true : inject(Router).parseUrl('/connexion');
