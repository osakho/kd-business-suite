# ADR-0004 — Application mobile en .NET MAUI

**Statut** : accepté (19/12/2026, validation de la phase 1 par Sakho)

## Contexte
Une application Android/iOS pour client, livreur, responsable, PDG, avec un mode hors ligne contrôlé pour le
livreur (§2). Le cahier propose .NET MAUI « ou alternative justifiée ».

## Décision
.NET MAUI, SQLite local, réutilisation du projet `KdBusiness.Contracts` (DTO C#) partagé avec le backend.

## Alternatives
- Flutter / React Native : écosystèmes riches, mais une deuxième pile de langage à maintenir et des contrats à
  dupliquer.
- PWA Angular : réutilise le front, mais hors ligne, signature, photo et géolocalisation moins fiables sur iOS.
  Reste une option pour l'espace client léger (à réévaluer en phase 6).

## Conséquences
- Compétences C# suffisent pour backend + mobile.
- Point de vigilance : maturité de MAUI sur certains composants (cartes, signature) à vérifier par un prototype
  en début de phase 6.
