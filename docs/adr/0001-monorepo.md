# ADR-0001 — Monorepo au démarrage

**Statut** : accepté (19/12/2026, validation de la phase 1 par Sakho)

## Contexte
Le cahier (§16) prévoit une organisation GitHub avec 5 dépôts (backend, frontend, mobile, infrastructure,
documentation). Aujourd'hui : un seul dépôt `osakho/kd-business-suite`, une équipe réduite, et un agent IA qui
travaille mieux quand il voit **tout** le contexte (contrats API, règles, docs) au même endroit.

## Décision
Un monorepo avec 5 dossiers racine qui correspondent exactement aux 5 dépôts cibles :
`backend/`, `frontend/`, `mobile/`, `infrastructure/`, `docs/`. La CI utilise des filtres de chemins.

## Alternatives
- 5 dépôts dès maintenant : conforme au cahier, mais les changements transverses (contrat API + front + mobile)
  demandent 3 PR synchronisées, et l'agent perd le contexte d'un dépôt à l'autre.

## Conséquences
- Une PR peut modifier le contrat et ses consommateurs d'un coup.
- Un seul `CLAUDE.md` racine + des `CLAUDE.md` par dossier si besoin.
- Séparation future possible avec `git filter-repo` par dossier, sans réorganiser le code.
