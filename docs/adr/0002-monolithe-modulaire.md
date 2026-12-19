# ADR-0002 — Monolithe modulaire

**Statut** : accepté (19/12/2026, validation de la phase 1 par Sakho)

## Contexte
19 domaines métier (§15), forte exigence d'intégrité (stocks, argent), équipe réduite, réseau et hébergement à
Nouakchott pas forcément très robustes. Le cahier demande un monolithe modulaire extractible (§1).

## Décision
Un seul déploiement (API + Worker), une seule base SQL Server, **un schéma et un DbContext par module**.
Communication inter-modules par contrats publiés et événements via Transactional Outbox.
Tests d'architecture qui cassent la CI si un module dépend des classes internes d'un autre.

## Alternatives
- Microservices : opérations distribuées, cohérence éventuelle sur l'argent, coût d'exploitation élevé. Rejeté.
- Monolithe classique en couches : rapide au début, mais les dépendances croisées rendent l'extraction impossible.

## Conséquences
- Transactions ACID locales pour les cas critiques (vente + mouvement de stock dans le même module ou via outbox).
- Un module pourra devenir un service : il a déjà son schéma, ses contrats et ses événements.
