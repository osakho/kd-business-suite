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
| P1-08 | Réponses aux décisions D1–D12 | accepté (19/12/2026) |

## Phase 2 — Fondations (en cours)
| ID | Story | Prio | Taille | Critères d'acceptation | Statut |
|---|---|---|---|---|---|
| F-01 | Squelette backend .NET 10 (solution, SharedKernel, Host, 1 module exemple) | M | M | `dotnet build` et `dotnet test` passent en CI ; tests d'architecture actifs | livré |
| F-02 | Docker Compose dev (SQL Server, Redis, API) | M | S | `docker compose up` puis `/health` répond 200 | livré (API lancée en local contre SQL Server du compose ; image Docker construite en CI) |
| F-03 | CI GitHub Actions (build, tests, scan secrets, dépendances) | M | S | PR bloquée si rouge | livré ; pipeline unique, essai de démarrage et publication des images ajoutés ([ADR-0007](../adr/0007-pipeline-ci-cd.md)) ; protection de branche à activer dans GitHub, déploiement en attente de D9 |
| F-04 | Organisation : groupe, sociétés, sites, caisses | M | M | 2 sociétés seedées (KDM, KDB) | livré (groupe, KDM, KDB, sites, caisse ; API lecture + création de site) |
| F-05 | Identité OIDC + JWT + MFA, permissions `ressource.action` | M | L | endpoint sans policy = test rouge ; admin ne peut pas recevoir de permission financière (RM-008) | partiel : permissions, refus par défaut, RM-008 en domaine ; OIDC à brancher sur Keycloak, persistance des rôles à faire |
| F-06 | Isolation multi-sociétés (filtre EF + RLS) | M | M | test : utilisateur KDM ne lit aucune donnée KDB (§16 accès inter-sociétés) | livré (filtre EF + RLS + blocage d'écriture, testé) |
| F-07 | Journal d'audit chaîné append-only | M | M | toute écriture produit une ligne ; altération détectée (RM-001, RM-704) | livré |
| F-08 | Idempotence des commandes d'écriture | M | S | même `Idempotency-Key` → même réponse, une seule écriture | livré |
| F-09 | Outbox + Worker + planificateur fuseau Nouakchott | M | M | événement publié une seule fois ; job 18 h 30 déclenché à l'heure locale | livré (planificateur maison, cf. ADR-0006) |
| F-10 | Paramètres métier audités, séquences de documents | M | S | numéros uniques sous concurrence | livré (paramètres en lecture ; modification validée à faire) |
| F-11 | Moteur de validation (règles, demandes, décisions) | M | L | créateur ne peut pas valider (RM-007) ; seuil PDG respecté (RM-702) | partiel : domaine + tests ; persistance et API à faire |
| F-12 | Squelette Angular (auth, i18n FR/AR-RTL/EN, thèmes clair/sombre, client API généré) | M | M | connexion + menu selon permissions | partiel : squelette, menu, i18n, thèmes, écrans tableau de bord, articles, stocks, achats, clients et provisions, mode démonstration local ; connexion OIDC et client API généré à faire |
| F-13 | Serilog + OpenTelemetry + corrélation | S | S | `CorrelationId` visible du front à l'audit | partiel : Serilog, OpenTelemetry, corrélation jusqu'à l'audit ; export OTLP à brancher |

## Phase 3 — Marchandises et ventes (en cours, livrée par lots)
Lot 1 = socle marchandises (V-01 à V-03), lot 2 = achats (V-06), lot 3 = clients, crédit et provisions (V-07, V-08), lot 4 = paiements (V-11), lot 5 = caisse POS (V-09). Lots suivants proposés :
retours et avoirs (V-10), puis inventaires, alertes, devis (V-04, V-05, V-12).

| ID | Story | Prio | Taille | Règles | Statut |
|---|---|---|---|---|---|
| V-01 | Catalogue, unités et conversions, prix historisés | M | L | RM-105 | livré (lot 1) ; validation des baisses de prix > 15 % à brancher sur le moteur de validation (F-11) |
| V-02 | Mouvements de stock et soldes (projection) | M | L | RM-101..103, RM-106 | livré (lot 1) : registre ajout seul (garde EF + trigger SQL), soldes projetés avec `rowversion`, CMP, transferts, contrepassation, vérification de projection |
| V-03 | Vente simultanée du dernier article | M | M | RM-106 (test §16) | livré (lot 1) : `Scenario_VenteSimultaneeDernierArticle_UneSeuleReussit_RM106` |
| V-04 | Inventaires tournants / surprise, double comptage | M | M | RM-104 | à faire |
| V-05 | Alertes de seuil + escalade | S | M | RM-107 | à faire (seuils déjà portés par l'article, événement `MouvementStockEnregistreIntegration` publié) |
| V-06 | Fournisseurs, BC, réceptions, factures, rapprochement 3 voies | M | L | RM-201..204 | livré (lot 2) : fournisseur validé par un autre (RIB modifié = revalidation), BC validé par un autre, réception par une 3e personne → entrées de stock via l'outbox, facture rapprochée à la saisie, autorisation de paiement ; circuit à seuils (DIR, PDG > 500 000 / > 1 000 000) en attente de F-11 ; demande d'achat et consultation non couvertes ; paiement en phase 4 |
| V-07 | Clients, plafond de crédit, blocage, déblocage PDG | M | M | RM-501 | livré (lot 3) : hausse de plafond validée par un autre (baisse immédiate), blocage avec motif, déblocage PDG par un autre que celui qui a bloqué, dérogation PDG à usage unique et durée limitée, contrôle de crédit `controle-credit` ; écran clients (les dérogations n'y sont pas : il manque la liste côté API) ; encours nul tant que les ventes à crédit n'existent pas (V-09) ; blocage automatique après 15 jours de retard (D2) à brancher avec les échéances |
| V-08 | Provisions (dépôt, consommation, remboursement), concurrence | M | M | RM-502..504 | livré (lot 3) : registre ajout seul (garde EF + trigger SQL), solde projeté avec `rowversion` et `CHECK (Solde >= 0)`, `Scenario_ConsommationsConcurrentes_SoldeJamaisNegatif_RM503`, remboursement demandé puis validé par un autre (PDG au-delà de 50 000) ; écran provisions et remboursements ; encaissement du dépôt et décaissement du remboursement à relier à la Trésorerie (phase 4) |
| V-09 | POS : détail/gros, paiement mixte, remises, tickets | M | L | RM-301, RM-302 | livré (lot 5) : prix lus au catalogue (détail/gros), remise au-delà du plafond vendeur validée par un autre (PDG au-delà de 10 % ou 50 000), paiement mixte espèces/mobile/provision/crédit = total exact, encaissement confirmé et destiné à la vente, sortie de stock synchrone et idempotente (`Scenario_VenteSimultaneeDernierArticle_AuPos_UneSeuleFinalisee_RM106`), échéance de crédit, compensation tracée si la finalisation échoue après la sortie, ticket ; sessions de caisse et clôture en phase 4, caisse hors ligne (D12) non traitée |
| V-10 | Retours, avoirs, annulations contrôlées | M | M | RM-302 | à faire |
| V-11 | Paiements : modèle d'encaissement, passerelles simulées, idempotence, webhooks | M | L | RM-307, RM-010 | livré (lot 4) : module Paiements, espèces confirmées à la saisie, mobile confirmé seulement par le fournisseur (webhook signé HMAC puis re-vérification, ou interrogation), `Scenario_DoubleConfirmationPaiement_UnSeulEncaissement_RM307`, notifications conservées en ajout seul, simulateur activable hors production ; virement en phase 4 (rapprochement bancaire) ; adaptateurs réels à écrire avec la documentation officielle (D6) |
| V-12 | Devis avec validité, expiration, versions | S | M | RM-902 | à faire |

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
