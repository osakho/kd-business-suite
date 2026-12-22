# Architecture détaillée — KD Business Suite (phase 1)

> Objectif du cahier : savoir à tout instant **où sont les marchandises, où est l'argent, quel est le résultat réel
> et qui porte la responsabilité de chaque opération**. Chaque choix ci-dessous sert cet objectif.

## 1. Vue d'ensemble

```mermaid
flowchart LR
  subgraph Clients
    WEB[ERP web Angular<br/>PDG, finance, caisse, stock...]
    MOB[App .NET MAUI<br/>client, livreur, responsable, PDG]
    SHOP[Boutique web<br/>Angular, phase 6]
  end
  subgraph Backend[".NET 10 LTS — monolithe modulaire"]
    API[API ASP.NET Core<br/>REST versionnée + SignalR]
    MODS[Modules métier<br/>Catalog, Inventory, Sales...]
    OUTBOX[Outbox + Worker<br/>événements, clôtures, alertes]
  end
  SQL[(SQL Server<br/>1 base, 1 schéma par module)]
  REDIS[(Redis<br/>cache, verrous, SignalR backplane)]
  IDP[Fournisseur d'identité<br/>OpenID Connect + MFA]
  PAY[Passerelles paiement<br/>Bankily, Masrvi, Seddad, BIMBANK<br/>simulées jusqu'à accès officiel]

  WEB --> API
  MOB --> API
  SHOP --> API
  API --> MODS --> SQL
  MODS --> OUTBOX --> SQL
  API --> REDIS
  API --> IDP
  OUTBOX --> PAY
```

| Élément | Choix | Pourquoi |
|---|---|---|
| Runtime backend | **.NET 10 LTS**, ASP.NET Core Web API | Version LTS demandée par le cahier ; support long (jusqu'à fin 2028), migration vers la LTS suivante planifiée. |
| Style | **Monolithe modulaire** ([ADR-0002](../adr/0002-monolithe-modulaire.md)) | Une petite équipe, un seul déploiement, transactions ACID simples, tout en gardant des frontières nettes pour extraire un module plus tard. |
| Persistance | **EF Core + SQL Server**, un schéma SQL par module | Intégrité forte (contraintes, transactions, `rowversion`) indispensable pour stocks et argent. |
| Frontend | **Angular** (dernière version stable au démarrage de la phase 2), standalone, Signals, TypeScript strict | Demandé par le cahier ; adapté aux grosses applications de gestion à formulaires. |
| Mobile | **.NET MAUI** ([ADR-0004](../adr/0004-mobile-maui.md)) | Partage des contrats C# avec le backend, SQLite local pour le hors ligne du livreur. |
| Identité | OpenID Connect + JWT, MFA ([ADR-0005](../adr/0005-identite-permissions.md)) | Standard, MFA exigé pour rôles financiers, pas de mots de passe gérés à la main. |
| Temps réel | SignalR (backplane Redis) | Tableau de bord PDG, alertes critiques immédiates. |
| Journalisation | Serilog (logs structurés) + OpenTelemetry | Corrélation des requêtes, supervision. |
| Tests | xUnit, Testcontainers SQL Server, tests d'architecture (NetArchTest) | Tester les règles de concurrence sur un vrai SQL Server, et empêcher les dépendances interdites entre couches. |

## 2. Structure du monorepo

Le cahier prévoit 5 dépôts dans une organisation GitHub. Phase 1–3 : **un monorepo** (`osakho/kd-business-suite`),
découpé dans les mêmes 5 dossiers, pour pouvoir séparer en dépôts plus tard sans réorganiser
([ADR-0001](../adr/0001-monorepo.md)).

```
kd-business-suite/
├── CLAUDE.md                  # règles pour l'agent IA (et les humains)
├── backend/                   # = futur kd-business-backend
│   ├── KdBusiness.sln
│   ├── src/
│   │   ├── BuildingBlocks/
│   │   │   ├── KdBusiness.SharedKernel/     # Entity, ValueObject, Money, Result, DomainEvent
│   │   │   ├── KdBusiness.Contracts/        # événements d'intégration et DTO publics inter-modules
│   │   │   └── KdBusiness.Infrastructure/   # Outbox, audit, horloge, multi-société, Serilog
│   │   ├── Modules/
│   │   │   ├── Catalog/
│   │   │   │   ├── Catalog.Domain/          # agrégats, règles RM-xxx, aucune dépendance technique
│   │   │   │   ├── Catalog.Application/     # commandes/requêtes CQRS, validation
│   │   │   │   ├── Catalog.Persistence/     # DbContext du schéma [catalog], migrations
│   │   │   │   └── Catalog.Api/             # endpoints du module
│   │   │   ├── Inventory/  Sales/  Treasury/  Accounting/  ... (même découpage)
│   │   └── Host/
│   │       ├── KdBusiness.Api/              # point d'entrée HTTP, composition des modules
│   │       └── KdBusiness.Worker/           # outbox, clôtures planifiées, alertes, escalades
│   └── tests/
│       ├── Architecture.Tests/              # règles de dépendances
│       ├── <Module>.Domain.Tests/           # tests unitaires des règles métier
│       └── Integration.Tests/               # Testcontainers SQL Server, scénarios du §16
├── frontend/                  # = futur kd-business-frontend (workspace Angular)
│   ├── apps/erp/              # ERP web
│   ├── apps/shop/             # boutique (phase 6)
│   └── libs/ (ui, auth, i18n, api-client généré depuis OpenAPI)
├── mobile/                    # = futur kd-business-mobile (.NET MAUI)
├── infrastructure/            # = futur kd-business-infrastructure (Docker, IaC, scripts SQL de sauvegarde)
├── docs/                      # = futur kd-business-documentation
└── .github/workflows/         # ci.yml (pipeline) + workflows réutilisables
```

### Règles de dépendance (vérifiées par tests d'architecture)

```mermaid
flowchart BT
  Domain --> SharedKernel
  Application --> Domain
  Application --> Contracts
  Persistence --> Application
  Api --> Application
  Host --> Api
  Host --> Persistence
```

1. `*.Domain` ne référence **ni** EF Core, **ni** ASP.NET, **ni** SQL Server (cahier §1 : les règles métier ne
   dépendent pas de l'interface ni de SQL Server).
2. Un module **n'appelle jamais** les classes internes d'un autre module. Il passe par `KdBusiness.Contracts`
   (requête synchrone via une interface publiée) ou par un **événement d'intégration** via l'outbox.
3. Un module **n'écrit jamais** dans le schéma SQL d'un autre module.

## 3. Modules (bounded contexts)

Correspondance avec les domaines du cahier §15. Les phases indiquent quand le module est livré.

| Module | Schéma SQL | Responsabilité | Phase |
|---|---|---|---|
| Identity | `identity` | utilisateurs, rôles, permissions, rattachement aux sociétés, MFA | 2 |
| Organization | `org` | groupe, sociétés, magasins, dépôts, points de vente, caisses | 2 |
| Audit | `audit` | journal append-only chaîné, registre d'enquête | 2 |
| Configuration | `config` | paramètres métier audités, seuils, devises, taux, numérotation | 2 |
| Catalog | `catalog` | articles, catégories, unités et conversions, prix, taxes | 3 |
| Inventory | `inventory` | mouvements de stock, soldes, inventaires, alertes de seuil | 3 |
| Procurement / Suppliers | `procurement` | fournisseurs, demandes, bons de commande, réceptions, factures fournisseurs | 3 |
| Sales / Customers | `sales` | clients, crédits, provisions, ventes, retours, avoirs, devis | 3 |
| Payments | `payments` | encaissements, connecteurs mobiles (simulés), idempotence, webhooks | 3 |
| Treasury | `treasury` | caisses, sessions, clôtures, dépôts, banques, rapprochements | 4 |
| Accounting | `accounting` | plan comptable, journaux, écritures, périodes, balance | 4 |
| Expenses / HR / Assets | `expenses`, `hr` | charges, budgets, RH, paie, immobilisations | 4 |
| Validation (Approvals) | `approvals` | moteur de validation configurable, seuils PDG | 2–3 |
| Brickworks | `brickworks` | ordres de fabrication, lots, coûts | 5 |
| Rentals | `rentals` | matériel unitaire, réservations, contrats, cautions | 5 |
| Logistics | `logistics` | tournées, livraisons, preuves, litiges | 5 |
| Notifications | `notif` | SMS, e-mail, push, SignalR | 2→ |
| Analytics / AI | `analytics` | vues de reporting, tableau de bord PDG, assistant IA | 4 / 7 |

## 4. Mécanismes transverses

### 4.1 Multi-sociétés
- Chaque table métier porte `SocieteId`. Un **filtre global EF Core** l'applique à toute requête à partir du contexte
  utilisateur (claim `societes`). Défense en profondeur : **Row-Level Security SQL Server** (prédicat sur
  `SESSION_CONTEXT('SocieteId')`) pour qu'un bug applicatif ne suffise pas à fuiter des données (RM-003).
- La consolidation Groupe passe par des vues de lecture dédiées, réservées aux rôles PDG / direction / auditeur.

### 4.2 Audit et traçabilité (RM-001, RM-704)
- Un intercepteur EF Core (`SaveChanges`) écrit dans `audit.JournalAudit` **dans la même transaction** que l'opération.
- Chaque ligne contient le hachage de la ligne précédente (chaînage) ; un job vérifie la chaîne chaque nuit.
- Le compte SQL de l'application n'a que `INSERT` + `SELECT` sur `audit` (pas de `UPDATE`/`DELETE`).
- Corrélation : `CorrelationId` (OpenTelemetry trace id) propagé du front à la base.

### 4.3 Écritures immuables (RM-002, RM-403)
- Stocks : **registre de mouvements** ; le solde est une projection recalculable.
- Comptabilité : écritures en ajout seul, contrepassation pour corriger.
- Périodes clôturées verrouillées (vérification en Domain + contrainte en base via trigger de garde).

### 4.4 Concurrence (cahier §16)
- `rowversion` sur les agrégats modifiables (soldes de stock, provisions, plafonds de crédit) → concurrence optimiste.
- Vente du dernier article / provisions concurrentes : décrément conditionnel atomique
  (`UPDATE ... SET Qte = Qte - @q WHERE Qte >= @q`) + nouvelle tentative contrôlée.
- **Idempotence** : chaque commande d'écriture porte une `Idempotency-Key` (en-tête HTTP) stockée dans
  `config.RequetesIdempotentes` ; obligatoire pour paiements, synchronisation mobile et webhooks (RM-307, RM-803).

### 4.5 Événements et Transactional Outbox
- Le module écrit son changement **et** l'événement dans `<schema>.Outbox` dans la même transaction.
- `KdBusiness.Worker` publie les événements (en mémoire d'abord ; un broker type RabbitMQ seulement si besoin réel).
- Exemple : `VenteValidee` → Inventory crée les mouvements, Accounting génère l'écriture, Analytics met à jour le
  tableau de bord.

### 4.6 Moteur de validation (RM-701, RM-702)
- Règle = (société, type d'opération, condition montant/risque) → circuit de validateurs (rôles), avec niveau PDG.
- L'opération reste en statut `EnAttenteValidation` ; la validation est elle-même auditée ; le créateur ne peut pas
  valider (RM-007).

### 4.7 Tâches planifiées
- Hangfire ou Quartz.NET dans `KdBusiness.Worker`, fuseau `Africa/Nouakchott` :
  ouverture des clôtures journalières (18 h 30), hebdomadaires (samedi 20 h), expiration des devis, escalades
  d'alertes, vérification de la chaîne d'audit, détection antifraude.

### 4.8 Hors ligne mobile (RM-803)
- SQLite local, file d'opérations avec identifiant client (GUID) unique, synchronisation idempotente,
  résolution de conflits côté serveur (le serveur fait foi pour stocks et argent).

### 4.9 Internationalisation
- FR (par défaut), AR (RTL), EN ; libellés métier traduisibles ; MRU + devises secondaires avec taux datés.

### 4.10 Paiements mobiles
- Interface `IPasserellePaiement` par fournisseur ; implémentation **simulée** jusqu'à accès officiel (RM-010).
  Aucune API inventée : le contrat interne est le nôtre, l'adaptateur réel sera écrit avec la documentation officielle.

## 5. Sécurité (résumé)
Voir [menaces.md](../securite/menaces.md) et [matrice-roles.md](../securite/matrice-roles.md).
HTTPS partout, MFA, secrets dans un coffre (jamais dans le dépôt), chiffrement au repos (TDE) et des champs sensibles
(RIB, salaires), sauvegardes testées par restauration mensuelle, environnements dev / préprod / prod.

## 6. Environnements et DevOps
- GitHub Actions ([ADR-0007](../adr/0007-pipeline-ci-cd.md)) : `ci.yml` enchaîne build et tests par dossier, scan de
  secrets, dépendances vulnérables, essai de démarrage des images, puis publication sur GHCR depuis `master`. CodeQL à part.
- Branche `master` à protéger : PR obligatoire et contrôle « CI verte » exigé.
- Déploiement : `infrastructure/docker/docker-compose.deploiement.yml`, avec les images `sha-<commit>` publiées.
- Docker Compose pour le dev local (API, Worker, SQL Server, Redis).
- Hébergement de production : **à décider** (cloud ou serveur local à Nouakchott, voir décisions à valider).
