# ADR-0003 — Registre de mouvements immuables

**Statut** : accepté (19/12/2026, validation de la phase 1 par Sakho)

## Contexte
Cahier §4 : « aucun ajustement direct de quantité ». §6 et §15 : écritures financières immuables, corrections
par contrepassation. Objectif antifraude : pouvoir reconstituer qui a fait quoi.

## Décision
- Le stock est la somme des lignes de `inventory.MouvementStock`. La table `inventory.SoldeStock` est une
  projection (avec `rowversion`) mise à jour dans la même transaction, recalculable à tout moment.
- Même principe pour caisses (`treasury.MouvementCaisse`), provisions (`sales.MouvementProvision`) et comptabilité
  (`accounting.LigneEcriture`).
- Pas de `UPDATE` ni de `DELETE` sur ces tables (droits SQL + revue de code).

## Conséquences
- Audit et rapprochement naturels ; correction = nouveau mouvement inverse avec motif.
- Les volumes grossissent : index sur (SocieteId, ArticleId, DepotId, DateMouvement) et archivage annuel.
