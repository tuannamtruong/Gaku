# Gaku

ASP.NET application for hiking across Europe.

## Architecture

### Deep dive

See [docs/architecture-software.md](docs/architecture-software.md) for more architectural details and diagrams.

### Clean Architecture Overview

```
Gaku.Domain                             business rules and data shapes
  ▲
  ├── Gaku.Application ◄─────┐          business workflows and capability contracts
  │     ▲                    │
  │     │                    │
  └── Gaku.Infrastructure ◄──│          technical implementations of those contracts
                         Frontend

```

**Dependency rule**: arrows point inward only — outer layers depend on inner layers, never the reverse. `Domain` must never reference `Application`, `Infrastructure`, or Frontend. `Application` must never reference `Infrastructure`.

### Frontend and Infrastructure

`Gaku.Api` and `Gaku.Web` reference Infrastructure **only** in `Program.cs` (the composition root) — `AddInfrastructure()`, DI wiring, startup seeding (`DataSeeder`). No page, component, or controller should import an Infrastructure type directly — all business interactions go through Application service interfaces. If code outside `Program.cs` references an Infrastructure namespace, it is a layering violation.

---

## Project

See [docs/class-diagram.md](docs/class-diagram.md) for per-project class diagrams.

### Project Map

```
src/
  Gaku.Domain/
    Entities/                   Aggregate roots + children
    Enums/
    ValueObjects/
  Gaku.Application/
    DTOs/
    Interfaces/
    Services/
    Extensions/
  Gaku.Infrastructure/
    Cache/
    Data/
    Data/Configurations/
    Migrations/
    Repositories/
    Services/
    Extensions/
  Gaku.Api/
    Endpoints/
    Program.cs
  Gaku.Web/
    Components/Layout/
    Components/Map/
    Pages/                      Home (map view), Trails (trail list)
    Services/
    wwwroot/js/
tests/
  Gaku.Domain.Tests/
  Gaku.Application.Tests/
  Gaku.Infrastructure.Tests/
  Gaku.Web.Tests/
```

### Naming Conventions

- **Entities, DTOs, value objects**: singular — `Trail`, `TrailDto`, `Coordinates`
- **C# folders**: plural — `Entities/`, `ValueObjects/`, `Endpoints/`, `Repositories/`, `Services/`, `Interfaces/`
- **Interfaces**: `I` prefix + singular noun — `ITrailRepository`, `IUnitOfWork`
- **DB tables**: singular — `Trail`, `Waypoint`, `Location` (EF default; do not pluralise)
- **Enums**: singular type name, plural only for `[Flags]` — `DifficultyLevel`, `TrailType`

## Key Design Decisions

### PostGIS spatial storage

`Coordinates` (domain value object) is mapped to a PostGIS `geography(Point,4326)` column via an EF Core `HasConversion` to `NetTopologySuite.Geometries.Point`. This keeps the Domain layer free of NTS types.
The `TrailRepository.GetNearbyAsync` uses `FromSqlRaw` with `ST_DWithin` to leverage the GIST spatial index.

### OpenStreetMap integration

- **Nominatim** (`/search`) — location geocoding and search
- **Overpass API** — retrieves hiking paths (`highway=path/track` + `sac_scale`, `route=hiking`) within the map bounds
- Tile URL template (`https://{s}.tile.openstreetmap.org/{z}/{x}/{y}.png`) is resolved client-side by Leaflet

### Leaflet JS interop

`LeafletInterop` (scoped service) loads `leaflet-interop.js` as an ES module via `IJSRuntime`. Map instances are keyed by element ID to support multiple maps on one page. The component calls `destroyMap` on `IAsyncDisposable.DisposeAsync` to prevent memory leaks.

### Blazor render mode

All interactive pages use `@rendermode InteractiveServer` so server-side services (EF Core, HTTP clients) are available directly without a separate API call from the frontend.

## Tech Stack

| Layer          | Technology                             |
| -------------- | -------------------------------------- |
| Runtime        | .NET 10                                |
| Backend API    | ASP.NET Core Minimal APIs              |
| Frontend       | Blazor Web App (InteractiveServer)     |
| Maps           | Leaflet.js + OpenStreetMap tiles       |
| ORM            | EF Core 10 + Npgsql                    |
| Database       | PostgreSQL 16 + PostGIS 3.4            |
| Backend tests  | xUnit + FluentAssertions + NSubstitute |
| Frontend tests | bUnit + NSubstitute                    |

## External API Rate Limits

| Service   | Policy                                                                 |
| --------- | ---------------------------------------------------------------------- |
| Nominatim | Max 1 req/sec; `User-Agent` header required                            |
| Overpass  | Public instance; avoid hammering; consider self-hosting for production |
| OSM Tiles | Tile Usage Policy applies; add attribution                             |

---

## Environment Variables (override in appsettings)

```
ConnectionStrings__DefaultConnection   PostgreSQL connection string
```

## Environment Files

All `.env` files are gitignored and must be created manually. Three files exist in the project:

### `.env` (repo root)

Used by: local `docker compose` and EF Core CLI tools.

| Variable                               | Responsibility                                                                                                 |
| -------------------------------------- | -------------------------------------------------------------------------------------------------------------- |
| `POSTGRES_DB`                          | Database name for the PostgreSQL container                                                                     |
| `POSTGRES_USER`                        | PostgreSQL login role                                                                                          |
| `POSTGRES_PASSWORD`                    | PostgreSQL login password                                                                                      |
| `ConnectionStrings__DefaultConnection` | Full ADO.NET connection string for the ASP.NET Core apps and EF Core migrations                                |
| `HOST_SYSTEM_REPO`                     | WSL path to the Windows clone used by Visual Studio (`make wsl_to_win`)                                        |
| `DOCKERHUB_USERNAME`                   | DockerHub account name used by `make docker_login` / `make docker_push`                                        |
| `DOCKERHUB_TOKEN`                      | DockerHub personal access token (Read/Write/Delete) — generate at hub.docker.com > Account Settings > Security |

### `infra/k8s/local/.env.k8s`

Used by: `make gaku_install_local` — creates the `gaku-secret` Kubernetes secret from it with `kubectl create secret --from-env-file`, for the local Postgres and the `gaku` Helm chart.

| Variable                               | Responsibility                                                 |
| -------------------------------------- | -------------------------------------------------------------- |
| `POSTGRES_DB`                          | Database name inside the cluster                               |
| `POSTGRES_USER`                        | PostgreSQL login role inside the cluster                       |
| `POSTGRES_PASSWORD`                    | PostgreSQL login password inside the cluster                   |
| `ConnectionStrings__DefaultConnection` | ADO.NET connection string used by the API and db-migrator pods |

### `infra/jenkins/local/.env`

Used by: `infra/jenkins/local/docker-compose.yml` to configure the Smee relay sidecar, and to pass the admin password and the tokens to the Jenkins controller as compose secrets, which `jenkins.yaml` loads as the `admin` user's password and as credentials.

| Variable          | Responsibility                                                                                                              |
| ----------------- | --------------------------------------------------------------------------------------------------------------------------- |
| `SMEE_URL`        | Smee.io channel URL that relays GitHub webhook payloads to the local Jenkins instance                                       |
| `JENKINS_ADMIN_PASSWORD` | Password of the Jenkins user `admin`; reset to this value on every controller start                                       |
| `GITHUB_TOKEN`    | Fine-grained GitHub PAT for the `Gaku` repo (Commit statuses read/write, Contents and Pull requests read); credential `github` |
| `DOCKERHUB_TOKEN` | DockerHub personal access token the pipeline pushes images with; credential `dockerhub`                                      |

---

## Local Development — PostgreSQL

PostgreSQL + PostGIS runs in Docker via the root `docker-compose.yml`. Credentials are read from `.env`.

```bash
# Start database only
docker compose up postgres -d

# Start database + run EF Core migrations
docker compose up postgres db-migrator -d

# Start full stack (postgres + migrations + api + web)
docker compose up --build -d
```

Ports: see [docs/ports.md](docs/ports.md).

Stop and remove containers (data volume is preserved):

```bash
docker compose down
```

---

## CICD + Infrastructure

> For CI/CD setup (Jenkins, pipeline, Smee) see [docs/cicd-workflow-local-first.md](docs/cicd-workflow-local-first.md).
> For local infrastructure (Kubernetes, Minikube) see [docs/infra-local.md](docs/infra-local.md).
> For AWS infrastructure (Terraform, AWS resources) see [docs/infra-aws.md](docs/infra-aws.md).
> For monitoring (Prometheus, Grafana, metric archive) see [docs/monitoring.md](docs/monitoring.md).
> For editing from Windows (VS Code + WSL, Visual Studio clone synced via git remotes) see [docs/dev-workflow-windows.md](docs/dev-workflow-windows.md).
