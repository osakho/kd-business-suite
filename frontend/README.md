# Frontend — KD Business Suite (Angular 22)

Workspace Angular multi-applications : `apps/erp` (ERP web) aujourd'hui, `apps/shop` (boutique, phase 6) plus tard.

## Commandes
| Besoin | Commande |
|---|---|
| Installer | `npm ci` |
| Lancer (proxy vers l'API `http://localhost:5080`) | `npm start` |
| Construire | `npm run build` |
| Tests (Vitest) | `npm test -- --watch=false` |

## Choix (phase 2, story F-12)
- **Composants standalone + signals**, pas de NgModule ; routes en chargement différé.
- **i18n à l'exécution** (`core/i18n`) : FR par défaut, AR en RTL (`dir="rtl"` posé sur `<html>`), EN. Un service à
  signals plutôt que `@angular/localize` : on change de langue sans recharger ni compiler une application par langue.
- **Thèmes clair / sombre** par variables CSS ; styles en propriétés logiques (`inline`/`block`) pour que le RTL
  fonctionne sans feuille de style dédiée.
- **Menu et routes selon les permissions** `ressource.action` (miroir de `CodesPermission` côté API). Le front ne fait
  que masquer : la sécurité réelle est dans l'API.
- **Idempotency-Key** ajoutée automatiquement à chaque écriture (`core/api/idempotence.interceptor.ts`).

## Limites connues
- Connexion : sélecteur de **profils de démonstration** ; la connexion OIDC (Keycloak, D10) arrive avec la suite de F-05.
- Client API généré depuis OpenAPI : à brancher (l'API expose déjà `/openapi/v1.json` en développement).
