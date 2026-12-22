# KD Business Suite

ERP multi-sociétés pour KD MARKET, KD BRIQUETERIE et les futures activités du groupe.

Objectif : zéro opération non tracée, rapprochement systématique des marchandises et des fonds.

## État
**Phase 2 — fondations** (backend .NET 10, Angular 22, CI). Phase 1 (conception) validée. Voir [docs/](docs/) :
- [Règles métier](docs/metier/regles-metier.md)
- [Architecture](docs/architecture/architecture.md) et [décisions (ADR)](docs/adr/README.md)
- [Modèle de données](docs/donnees/modele-donnees.md)
- [Rôles, permissions, validations](docs/securite/matrice-roles.md) · [Menaces](docs/securite/menaces.md)
- [Backlog](docs/backlog/backlog.md) · [Décisions à valider](docs/decisions-a-valider.md)

## Stack cible
.NET 10 LTS (ASP.NET Core, EF Core) · SQL Server · Angular · .NET MAUI · Redis · GitHub Actions.

## Organisation du dépôt
| Dossier | Contenu |
|---|---|
| `backend/` | solution .NET 10 (`KdBusiness.slnx`) : socle, modules, hôtes API et Worker, tests |
| `frontend/` | workspace Angular 22 (`apps/erp`) |
| `mobile/` | .NET MAUI (phase 6) |
| `infrastructure/` | Docker Compose de développement et de déploiement, scripts de la CI |
| `docs/` | règles, architecture, ADR, backlog |

## Voir l'application (démonstration locale)
Seul prérequis : Docker Desktop démarré. Double-cliquer sur `infrastructure/demo/demarrer-demo.cmd` (Windows) ou lancer
`infrastructure/demo/demarrer-demo.sh` (Linux, macOS). Le navigateur s'ouvre sur http://localhost:4300 : choisir un profil
(PDG, magasinier, responsable des ventes…), sans mot de passe, sur des données fictives.

- Repartir de zéro : `demarrer-demo.cmd -Reinitialiser` (ou `demarrer-demo.sh --reinitialiser`).
- Arrêter : bouton stop du projet `kd-business-demo` dans Docker Desktop.
- Le mode démonstration (`Demo:Actif`) n'existe qu'en `Development` : ailleurs, l'API refuse de démarrer avec ce réglage.

## Démarrer en local (développement)
```bash
cd infrastructure/docker && cp .env.exemple .env   # choisir un mot de passe SQL
docker compose up -d sqlserver redis
cd ../../backend
dotnet user-secrets set "ConnectionStrings:KdBusiness" "Server=localhost;Database=KdBusiness;User Id=sa;Password=<mot de passe>;TrustServerCertificate=True" --project src/Host/KdBusiness.Api
dotnet run --project src/Host/KdBusiness.Api        # migre, amorce KDM/KDB, écoute sur http://localhost:5080
curl http://localhost:5080/health                    # Healthy
cd ../frontend && npm ci && npm start                # http://localhost:4200
# Profils et données fictives sans Keycloak : Demo__Actif=true avant dotnet run, et le Worker lancé à côté
```
