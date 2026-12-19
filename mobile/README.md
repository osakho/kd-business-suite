# Mobile — .NET MAUI (phase 6)

Rien n'est encore codé ici, volontairement : le backlog place l'application mobile (client, livreur hors ligne, PDG)
en **phase 6**, une fois les API métier stables. Ce qui est déjà prêt côté serveur pour elle :

- **Contrats C# partagés** : `backend/src/BuildingBlocks/KdBusiness.Contracts` (ADR-0004).
- **Identifiants GUID v7** générés côté client : un livreur hors ligne crée ses opérations sans le serveur.
- **Idempotence** (`Idempotency-Key`, F-08) : la file de synchronisation hors ligne pourra rejouer ses envois sans
  créer de doublons (RM-803).

Pourquoi ne pas créer le projet MAUI maintenant : il exige les workloads Android/iOS (macOS pour iOS) que la CI Linux
n'a pas ; un squelette vide coûterait du temps de CI sans rien vérifier.
