# ADR-0006 — Choix techniques des fondations (phase 2)

**Statut** : proposé (livré avec la PR de phase 2, à valider par Sakho)

## Contexte
La phase 2 pose le socle sur lequel tous les modules métier vont s'appuyer. Chaque mécanisme transverse doit être
**impossible à oublier** pour un développeur (humain ou agent IA) qui ajoute un module.

## Décisions
| Sujet | Choix | Pourquoi | Alternative écartée |
|---|---|---|---|
| Règles transverses | Concentrées dans `ModuleDbContext` (filtre société, garde registre, audit chaîné, outbox) | Un module qui hérite de la classe de base est conforme par construction | Intercepteurs à enregistrer par module : oubli possible |
| Audit chaîné | `audit.JournalAudit` écrit dans la transaction du module ; verrou `sp_getapplock` + colonne `Numero` continue ; trigger `INSTEAD OF UPDATE, DELETE` | Le verrou garantit une chaîne linéaire même sous concurrence ; `Numero` détecte une suppression, le hachage une modification, le trigger bloque les erreurs simples | Chaînage asynchrone par le Worker : fenêtre pendant laquelle une ligne n'est pas protégée |
| Isolation société | Filtre global EF Core **et** Row-Level Security SQL (`SESSION_CONTEXT('kd.societes')` posé en lecture seule à chaque connexion) | Défense en profondeur : un `IgnoreQueryFilters()` ou du SQL brut ne suffit pas à fuiter (testé) | Filtre EF seul |
| Contexte hors HTTP | `ContexteSysteme` explicite avec la liste des sociétés | Aucun « mode bypass » : même le système déclare ce qu'il touche | Contexte « super-utilisateur » qui contourne les filtres |
| Médiation | Services d'application simples, **pas de MediatR** | Licence commerciale de MediatR depuis 2025, et le code reste lisible sans indirection | MediatR / bibliothèque CQRS |
| Numérotation | `MERGE … WITH (HOLDLOCK) … OUTPUT` en une instruction | Unicité sous concurrence sans lire-puis-écrire (40 appels parallèles testés) | Séquences SQL : une séquence par (société, type, exercice) à créer dynamiquement |
| Idempotence | Filtre d'endpoint `ExigerIdempotence()` + table `config.RequeteIdempotente` (clé + utilisateur + empreinte) | Rejeu = même réponse ; même clé avec un autre corps = 422 ; requête concurrente = 409 | Idempotence dans chaque cas d'utilisation |
| Planification | `TachePlanifiee` maison sur fuseau IANA | Une seule instance de Worker en phase 2 ; aucune dépendance | Hangfire / Quartz.NET : à adopter si plusieurs Workers (verrou distribué nécessaire) |
| Tests | xUnit v3 ; **Testcontainers SQL Server** ; tests d'architecture par réflexion | RLS, triggers, verrous et concurrence n'existent pas en base mémoire | EF InMemory / SQLite : faux positifs sur exactement ce qui compte |
| Autorisation | Policies `perm:<ressource.action>` fabriquées à la volée + **politique de repli = authentifié** | Un endpoint oublié est fermé par défaut ; un test liste les endpoints sans permission | Attributs de rôle |
| Frontend i18n | Service à signals (FR, AR-RTL, EN) | Changement de langue sans rechargement | `@angular/localize` (une compilation par langue) |

## Conséquences
- Les écritures auditées sont sérialisées au commit (verrou de chaîne). Acceptable pour le volume visé (quelques
  dizaines d'opérations par minute) ; à mesurer en phase 3, sinon chaîner par société.
- La numérotation utilise sa propre connexion : un numéro peut être « perdu » si la transaction appelante échoue
  (trou dans la séquence). À traiter en phase 3 en partageant la transaction (exigence « continue » de RM-901).
- Le compte SQL applicatif de production devra n'avoir que `INSERT, SELECT` sur `audit` (script dans
  `infrastructure/`, phase 4 avec l'hébergement D9).
