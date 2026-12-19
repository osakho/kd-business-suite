# Backlog priorisé

Priorité **MoSCoW** (M = indispensable, S = important, C = confort) et **lots** alignés sur les phases du cahier.
Chaque story a des critères d'acceptation testables et cite les règles `RM-xxx`. Taille : XS/S/M/L.

## Phase 1 — Conception (ce dépôt, en cours)
| ID | Livrable | Statut |
|---|---|---|
| P1-01 | Règles métier numérotées | livré (à valider) |
| P1-02 | Architecture + ADR | livré (à valider) |
| P1-03 | Modèle de données logique | livré (à valider) |
| P1-04 | Matrices rôles / permissions / validations | livré (à valider) |
| P1-05 | Analyse des menaces | livré (première version) |
| P1-06 | Backlog priorisé | livré |
| P1-07 | Cas d'utilisation détaillés (POS, clôture, réception, provision) | à faire |
| P1-08 | Réponses aux décisions D1–D12 | en attente de Sakho |

## Phase 2 — Fondations (prochain lot)
| ID | Story | Prio | Taille | Critères d'acceptation |
|---|---|---|---|---|
| F-01 | Squelette backend .NET 10 (solution, SharedKernel, Host, 1 module exemple) | M | M | `dotnet build` et `dotnet test` passent en CI ; tests d'architecture actifs |
| F-02 | Docker Compose dev (SQL Server, Redis, API) | M | S | `docker compose up` puis `/health` répond 200 |
| F-03 | CI GitHub Actions (build, tests, scan secrets, dépendances) | M | S | PR bloquée si rouge |
| F-04 | Organisation : groupe, sociétés, sites, caisses | M | M | 2 sociétés seedées (KDM, KDB) |
| F-05 | Identité OIDC + JWT + MFA, permissions `ressource.action` | M | L | endpoint sans policy = test rouge ; admin ne peut pas recevoir de permission financière (RM-008) |
| F-06 | Isolation multi-sociétés (filtre EF + RLS) | M | M | test : utilisateur KDM ne lit aucune donnée KDB (§16 accès inter-sociétés) |
| F-07 | Journal d'audit chaîné append-only | M | M | toute écriture produit une ligne ; altération détectée (RM-001, RM-704) |
| F-08 | Idempotence des commandes d'écriture | M | S | même `Idempotency-Key` → même réponse, une seule écriture |
| F-09 | Outbox + Worker + planificateur fuseau Nouakchott | M | M | événement publié une seule fois ; job 18 h 30 déclenché à l'heure locale |
| F-10 | Paramètres métier audités, séquences de documents | M | S | numéros uniques sous concurrence |
| F-11 | Moteur de validation (règles, demandes, décisions) | M | L | créateur ne peut pas valider (RM-007) ; seuil PDG respecté (RM-702) |
| F-12 | Squelette Angular (auth, i18n FR/AR-RTL/EN, thèmes clair/sombre, client API généré) | M | M | connexion + menu selon permissions |
| F-13 | Serilog + OpenTelemetry + corrélation | S | S | `CorrelationId` visible du front à l'audit |

## Phase 3 — Marchandises et ventes
| ID | Story | Prio | Taille | Règles |
|---|---|---|---|---|
| V-01 | Catalogue, unités et conversions, prix historisés | M | L | RM-105 |
| V-02 | Mouvements de stock et soldes (projection) | M | L | RM-101..103, RM-106 |
| V-03 | Vente simultanée du dernier article | M | M | RM-106 (test §16) |
| V-04 | Inventaires tournants / surprise, double comptage | M | M | RM-104 |
| V-05 | Alertes de seuil + escalade | S | M | RM-107 |
| V-06 | Fournisseurs, BC, réceptions, factures, rapprochement 3 voies | M | L | RM-201..204 |
| V-07 | Clients, plafond de crédit, blocage, déblocage PDG | M | M | RM-501 |
| V-08 | Provisions (dépôt, consommation, remboursement), concurrence | M | M | RM-502..504 |
| V-09 | POS : détail/gros, paiement mixte, remises, tickets | M | L | RM-301, RM-302 |
| V-10 | Retours, avoirs, annulations contrôlées | M | M | RM-302 |
| V-11 | Paiements : modèle d'encaissement, passerelles simulées, idempotence, webhooks | M | L | RM-307, RM-010 |
| V-12 | Devis avec validité, expiration, versions | S | M | RM-902 |

## Phase 4 — Argent et résultat
Sessions et clôtures de caisse 18 h 30 (RM-303/304), clôture hebdo samedi 20 h (RM-305), verrouillage de période
(RM-306), dépôts et rapprochement bancaire (RM-401/402), comptabilité générée depuis les événements (RM-403),
charges et budgets, marges et résultat estimé (RM-404), tableau de bord PDG temps réel, détections antifraude
(RM-705).

## Phases 5 à 7
- **5** : briqueterie (OF, lots, coûts), location (anti double réservation), logistique (workflow, preuves).
- **6** : boutique web, app MAUI (client, livreur hors ligne, PDG), connecteurs paiement réels si accès.
- **7** : assistant IA (lecture seule, données vérifiables, permissions), prévisions avec incertitude.

## Scénarios de test obligatoires (cahier §16)
Vente simultanée du dernier article · double confirmation de paiement · provisions concurrentes · seuil PDG ·
clôture pendant transaction · livraison partielle · coupure Internet · accès inter-sociétés · dépôt bancaire
doublé · modification après clôture. Chacun devient un test d'intégration nommé `Scenario_<Nom>`.
