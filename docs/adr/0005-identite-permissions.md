# ADR-0005 — Identité et permissions

**Statut** : accepté (19/12/2026, validation de la phase 1 par Sakho)

## Contexte
17 rôles (§14), permissions par action (lire, créer, modifier, valider, annuler, exporter, clôturer), isolation
par société, MFA, et l'admin IT ne doit pas avoir de droits financiers.

## Décision
- Authentification OpenID Connect (fournisseur à choisir : Keycloak auto-hébergé ou Microsoft Entra ID), MFA
  obligatoire pour les rôles financiers et validateurs.
- Autorisation **par permission**, pas par rôle : `ressource.action` (ex. `ventes.annuler`). Un rôle est un
  ensemble de permissions ; une affectation = (utilisateur, rôle, société).
- Contrôle en 3 niveaux : policy ASP.NET Core sur l'endpoint, filtre société EF Core, Row-Level Security SQL.
- Les permissions financières sont **non attribuables** au rôle Administrateur technique (contrôle codé, pas
  seulement paramétré).

## Conséquences
- La matrice de [matrice-roles.md](../securite/matrice-roles.md) devient un jeu de données de seed versionné.
- Les changements de droits sont des opérations sensibles auditées et validées.
