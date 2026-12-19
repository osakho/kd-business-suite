# KD Business Suite

ERP multi-sociétés pour KD MARKET, KD BRIQUETERIE et les futures activités du groupe.

Objectif : zéro opération non tracée, rapprochement systématique des marchandises et des fonds.

## État
**Phase 1 — conception.** Voir [docs/](docs/) :
- [Règles métier](docs/metier/regles-metier.md)
- [Architecture](docs/architecture/architecture.md) et [décisions (ADR)](docs/adr/README.md)
- [Modèle de données](docs/donnees/modele-donnees.md)
- [Rôles, permissions, validations](docs/securite/matrice-roles.md) · [Menaces](docs/securite/menaces.md)
- [Backlog](docs/backlog/backlog.md) · [Décisions à valider](docs/decisions-a-valider.md)

## Stack cible
.NET 10 LTS (ASP.NET Core, EF Core) · SQL Server · Angular · .NET MAUI · Redis · GitHub Actions.

## Organisation du dépôt
`backend/` · `frontend/` · `mobile/` · `infrastructure/` · `docs/` (créés au fil des phases).
