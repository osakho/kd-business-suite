# ADR-0007 — Pipeline CI/CD

**Statut** : proposé (à valider par Sakho avec la PR du pipeline)

## Contexte
Le 22/12/2026, deux mises à jour Dependabot dont les contrôles étaient rouges ont été fusionnées et ont cassé `master`
(paquets .NET 11 sur un projet .NET 10, TypeScript 7 refusé par Angular 22). Les contrôles existaient, mais rien
n'obligeait à les attendre. De plus, les workflows filtrés par dossier ne peuvent pas être rendus obligatoires : quand
ils ne se lancent pas, GitHub attend leur résultat indéfiniment. L'hébergement (D9) n'est pas encore choisi.

## Décisions
| Sujet | Choix | Pourquoi | Alternative écartée |
|---|---|---|---|
| Verdict | Un workflow `ci.yml` et un job final **« CI verte »** qui rend toujours un résultat | Un seul contrôle à exiger dans la protection de branche | Exiger chaque workflow : une PR de documentation resterait bloquée |
| Périmètre | PR : seuls les dossiers modifiés ; `master` : tout | Rapide en PR, complet avant publication | Tout relancer à chaque PR |
| Essai de démarrage | La pile de déploiement est lancée avec les vraies images : migrations, `/health`, page web, refus sans jeton, Worker | Les tests unitaires ne voient pas une image qui ne démarre pas | Se contenter de construire les images |
| Livraison | Les images **essayées** sont publiées telles quelles sur GHCR, étiquetées `sha-<commit>` | On déploie ce qui a été testé ; revenir en arrière = reprendre l'étiquette précédente | Reconstruire au déploiement : le contenu peut différer |
| Migrations | Tâche unique `KdBusiness.Api --migrer` avant l'API et le Worker | Une migration en échec bloque la mise en service ; pas de course entre instances | Migrer au démarrage de l'API |
| Dépendances | Pas de version majeure automatique pour la plateforme (.NET, EF, Serilog, TypeScript) | Elles se montent avec la plateforme elle-même | Tout grouper |

## Conséquences
- La protection de `master` (PR obligatoire et « CI verte » exigée) s'active dans GitHub ; sans elle, une PR rouge
  reste fusionnable.
- Le déploiement automatique vers un serveur sera ajouté quand D9 sera tranchée. `docker-compose.deploiement.yml` est
  la base commune ; il reste à y ajouter HTTPS, sauvegardes et compte SQL applicatif restreint (ADR-0006).
- Revenir à une version précédente ne défait pas une migration : une migration doit rester compatible avec la version
  d'avant (ajouter d'abord, supprimer dans une version ultérieure).
