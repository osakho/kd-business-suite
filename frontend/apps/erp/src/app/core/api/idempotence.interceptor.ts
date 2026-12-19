import { HttpInterceptorFn } from '@angular/common/http';

const METHODES_ECRITURE = new Set(['POST', 'PUT', 'PATCH', 'DELETE']);

/**
 * F-08 : chaque écriture porte une Idempotency-Key unique. Si l'appel est rejoué (réseau instable, double clic),
 * l'API renvoie la même réponse sans écrire deux fois. Un appelant peut fournir sa propre clé (ex. reprise d'une file hors ligne).
 */
export const idempotenceInterceptor: HttpInterceptorFn = (requete, suivant) => {
  if (!METHODES_ECRITURE.has(requete.method) || requete.headers.has('Idempotency-Key')) {
    return suivant(requete);
  }
  return suivant(requete.clone({ setHeaders: { 'Idempotency-Key': crypto.randomUUID() } }));
};
