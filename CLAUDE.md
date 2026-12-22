# CLAUDE.md — KD Business Suite

Ce fichier est lu automatiquement par Claude Code au début de chaque session dans ce dépôt. Il donne le contexte
et les règles **non négociables**. Les détails sont dans `docs/` : ne pas les recopier ici, les lire au besoin.

## Le projet en une phrase
ERP multi-sociétés (KD MARKET quincaillerie/matériaux, KD BRIQUETERIE, futures sociétés du groupe) en Mauritanie,
dont le but est de savoir à tout instant **où sont les marchandises, où est l'argent, quel est le résultat réel et
qui est responsable de chaque opération**.

## Langue
- Documentation, messages de commit, PR, libellés métier : **français**.
- Code (classes, méthodes, variables) : noms du domaine en français (`Vente`, `MouvementStock`, `SessionCaisse`),
  mots techniques en anglais (`Repository`, `Handler`, `Dto`). Pas de mélange dans un même nom.

## Où trouver quoi
| Besoin | Fichier |
|---|---|
| Règles métier numérotées `RM-xxx` | `docs/metier/regles-metier.md` |
| Architecture, modules, mécanismes transverses | `docs/architecture/architecture.md` |
| Décisions d'architecture | `docs/adr/` |
| Tables et conventions SQL | `docs/donnees/modele-donnees.md` |
| Rôles, permissions, seuils de validation | `docs/securite/matrice-roles.md` |
| Menaces et fraudes à couvrir | `docs/securite/menaces.md` |
| Points non tranchés | `docs/decisions-a-valider.md` |
| Backlog et critères d'acceptation | `docs/backlog/backlog.md` |

## Règles non négociables (à respecter dans tout code)
1. **Tout est tracé** : chaque écriture métier passe par le mécanisme d'audit (date serveur UTC, auteur, session,
   corrélation, motif). Jamais d'écriture SQL directe qui contourne l'audit. (RM-001)
2. **Rien n'est supprimé** : pas de `DELETE` ni d'`UPDATE` de montant/quantité sur les tables registre
   (`MouvementStock`, `MouvementTresorerie`, `MouvementProvision`, `LigneEcriture`, `JournalAudit`). Correction =
   contrepassation ou mouvement inverse avec motif. (RM-002, RM-403)
3. **Stock = somme des mouvements**. Aucun setter public de quantité sur un solde. (RM-101)
4. **Isolation par société** : toute entité métier a `SocieteId` ; ne jamais désactiver le filtre global
   (`IgnoreQueryFilters`) hors du module Analytics/consolidation, et jamais sans test. (RM-003)
5. **Argent** : `decimal` uniquement (jamais `double`/`float`), type valeur `Montant` (valeur + devise),
   arrondis explicites. (RM-005)
6. **Un dépôt bancaire est un transfert**, jamais du chiffre d'affaires. (RM-401)
7. **Idempotence** : paiements, webhooks et synchronisation mobile exigent une clé d'idempotence. (RM-307, RM-803)
8. **Séparation des tâches** : le créateur d'une opération ne peut pas la valider ; l'administrateur technique n'a
   aucune permission financière. (RM-007, RM-008)
9. **Périodes clôturées verrouillées** : aucune écriture datée dans une période clôturée. (RM-306)
10. **Pas d'API inventée** : Bankily, Masrvi, Seddad, BIMBANK sont simulés derrière `IPasserellePaiement` jusqu'à
    accès officiel. (RM-010)
11. **IA** : aucune décision financière irréversible automatique ; l'assistant ne lit que ce que l'utilisateur a
    le droit de lire. (RM-009)
12. **Ne jamais dire « terminé » sans tests qui passent.** Toute limite connue est écrite dans la PR.

## Architecture (rappel court)
- Monolithe modulaire .NET 10 LTS. Par module : `Domain` → `Application` → `Persistence` / `Api`.
- `Domain` ne dépend d'aucun framework (ni EF Core, ni ASP.NET). Les tests d'architecture le vérifient.
- Un module ne référence jamais l'intérieur d'un autre : passer par `KdBusiness.Contracts` ou un événement outbox.
- Un schéma SQL par module ; un module n'écrit que dans son schéma.
- Heure métier : `Africa/Nouakchott`. Clôture journalière 18 h 30, hebdomadaire samedi 20 h.

## Façon de travailler
- Une branche et une PR par story du backlog ; la PR cite les `RM-xxx` et les critères d'acceptation couverts.
- Écrire d'abord le test du scénario métier (ex. `Scenario_VenteSimultaneeDernierArticle`), puis le code.
- Si une règle est ambiguë ou marquée « à valider » : utiliser la valeur proposée **comme paramètre**, et
  signaler la question dans la PR plutôt que de trancher seul.
- Ne jamais committer de secret (chaînes de connexion, clés). Utiliser `dotnet user-secrets` en local.

## Commandes
| Besoin | Commande (depuis la racine) |
|---|---|
| Build backend | `cd backend && dotnet build` (avertissements = erreurs) |
| Tests backend | `cd backend && dotnet test` (Docker requis : Testcontainers lance SQL Server) |
| Un seul projet de tests | `dotnet test backend/tests/Integration.Tests` |
| Nouvelle migration | `cd backend && dotnet tool restore && dotnet ef migrations add <Nom> -p src/Modules/<M>/<M>.Persistence -c <M>DbContext -o Migrations` |
| Frontend | `cd frontend && npm ci && npm run build && npm test -- --watch=false` |
| Essai de démarrage des images | `infrastructure/ci/verifier-demarrage.sh` (images `kd/api:ci`, `kd/worker:ci`, `kd/web:ci` construites avant) |
| Démonstration locale (données fictives) | `infrastructure/demo/demarrer-demo.sh` ou `.cmd` → http://localhost:4300 |
| Environnement local | `cd infrastructure/docker && docker compose up -d sqlserver redis` |

## Ajouter un module (recette)
1. `Modules/<M>/<M>.Domain` (réf. SharedKernel seulement), `.Application`, `.Persistence`, `.Api`.
2. Le DbContext **hérite de `ModuleDbContext`** (filtre société, audit chaîné, outbox, garde registre : automatiques).
3. Migration initiale + RLS : `RowLevelSecurity.CreerPredicat/CreerPolitique` pour chaque table à `SocieteId`.
4. Endpoints : `.ExigerPermission(CodesPermission.X)` sur **chacun** (sinon test rouge) ; `.ExigerIdempotence()` sur
   les écritures d'argent et de synchronisation.
5. Ajouter le module dans `Composition.Modules` (API) et dans le Worker ; ajouter son nom dans `Architecture.Tests`.
