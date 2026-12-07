# `GET /api/trails/nearby` returns 500: `relation "trails" does not exist`

## 1. Symptoms

### 1.1 Observed failure

Found on 2026-11-28 by the `waves` run of `scripts/api-traffic.py` against minikube, recorded in
[Load profiles for the API traffic script §4 Findings](../archive/2026-11-28-api-traffic-profile-local.md#4-findings).
Every request to `/api/trails/nearby` with `lat`, `lon` and `radiusKm` returned 500, 606 in that run. The API log
gave the cause:

```
relation "trails" does not exist
```

Only this line was kept, and the cluster has been stopped since. [§3.2 Surfacing the problem](#32-surfacing-the-problem)
brings back the full exception. A request without the parameters returns 400, because binding fails before the query
runs.

### 1.2 Where it surfaces

| Where | Command | Shows |
| --- | --- | --- |
| HTTP, minikube port-forward | `curl -s -o /dev/null -w '%{http_code}\n' 'http://localhost:8082/api/trails/nearby?lat=47.4567&lon=10.9845&radiusKm=10'` | `500` |
| API log, minikube | `kubectl -n gaku logs deploy/gaku-api` | an exception with the line in [§1.1 Observed failure](#11-observed-failure) |
| API log, docker compose | `docker compose logs gaku-api` | the same exception |
| Prometheus | the query below | a series with `http_route="/api/trails/nearby"` |
| `scripts/api-traffic.py` | its output every 5 seconds | a `500` count of about 17% of all requests |

```promql
sum by (http_route) (rate(microsoft_aspnetcore_hosting_http_server_request_duration_count{container="gaku-api", http_response_status_code=~"5.."}[2m]))
```

### 1.3 Effect

- The nearby search is unusable through the API in every environment built from the committed migrations: minikube,
  staging, production and docker compose.
- The Blazor app is not affected. No page in `src/Gaku.Web` calls `GetNearbyAsync`; the trails on the home map
  (`MapInfoDto.NearbyTrails`) come from Overpass, not from the database.
- The baseline in [Monitoring §2.3 Normal traffic](../monitoring.md#23-normal-traffic) was measured while 17% of the
  requests failed. Those requests throw instead of running PostGIS, so CPU per request and the capacity estimate
  there are skewed.

## 2. Root cause

`TrailRepository.GetNearbyAsync` uses raw SQL so that `ST_DWithin` can use the GIST index on `start_point`
(`src/Gaku.Infrastructure/Repositories/TrailRepository.cs:26`):

```csharp
return await context.Trails
    .FromSqlRaw("""
        SELECT * FROM trails
        WHERE ST_DWithin(
            start_point::geography,
            ST_SetSRID(ST_MakePoint({0}, {1}), 4326)::geography,
            {2}
        )
        ...
        """, center.Longitude, center.Latitude, radiusKm * 1000)
```

The initial commit `baf82b0` mapped the table with `builder.ToTable("trails")`, and the SQL matched. Commit `d13a4e4`
(2026-05-06, "Adjust the table names to following the name convention.") renamed the tables to the singular names
the naming convention in `CLAUDE.md` asks for:

```diff
-        builder.ToTable("trails");
+        builder.ToTable("Trail");
```

`20260506160058_InitialCreate` creates the table under the new name, and neither later migration renames it. EF Core
quotes every identifier it generates, so PostgreSQL keeps the capital letter and the table is `"Trail"`. PostgreSQL
folds unquoted identifiers to lowercase, so `FROM trails` looks for `trails`, and `FROM Trail` without quotes would
look for `trail`; neither exists. The columns `start_point` and `end_point` kept their names through
`HasColumnName`, so the table name is the only mismatch.

The query has failed since `d13a4e4`, and nothing noticed for seven months:

- The SQL is a string. Neither the compiler nor EF Core's model knows the table name inside it, and regenerating the
  migrations after the rename left it alone.
- No test runs the query. `tests/Gaku.Application.Tests` replaces `ITrailRepository` with an NSubstitute fake, and
  `tests/Gaku.Infrastructure.Tests` covers only `OpenStreetMapService`. No test runs a repository against PostgreSQL.
- Nothing else calls the endpoint. Gaku.Web does not use it, and the pipeline's smoke test (`helm test` and `curl` in
  `infra/jenkins/aws/Jenkinsfile`) requests only `/api/health`, `/health` and `/api/echo`.

`scripts/api-traffic.py` was the first caller: it sends 17% of its requests to the endpoint.

## 3. Reproduction

The bug is present on `master` at `6d788f83291d7cdf6f6bc0b85d3fcc2c89c67196`, so no checkout is needed while it is
open. The steps use docker compose, which is faster than minikube and runs the same migrations.

### 3.1 Setup

```bash
docker compose up --build -d    # postgres, db-migrator, gaku-api, gaku-web; the API seeds 3 trails at startup
```

### 3.2 Surfacing the problem

```bash
curl -s -o /dev/null -w '%{http_code}\n' 'http://localhost:8080/api/trails/nearby?lat=47.4567&lon=10.9845&radiusKm=10'   # 500
docker compose logs gaku-api | grep 'relation "trails"'    # the exception with the line from §1.1
```

The same SQL in `psql` shows the table name and that the query works once it is quoted:

```bash
docker compose exec -T postgres sh -c 'psql -U "$POSTGRES_USER" -d "$POSTGRES_DB"' <<'SQL'
\dt
SELECT count(*) FROM trails;    -- ERROR:  relation "trails" does not exist
SELECT "Name" FROM "Trail"      -- Zugspitze Summit Trail
WHERE ST_DWithin(start_point::geography, ST_SetSRID(ST_MakePoint(10.9845, 47.4567), 4326)::geography, 10000);
SQL
```

`\dt` lists `Trail`, `Waypoint` and `Location`, with no `trails`.

### 3.3 Cleanup

```bash
docker compose down    # keeps the data volume
```

Skip this if the stack was already running before [§3.1 Setup](#31-setup).

## 4. Candidate solutions

| # | Option | Buys | Costs |
| --- | --- | --- | --- |
| 1 | Quote the name: `FROM "Trail"` | One-word change, matches the convention | Still a string; the next rename breaks it again without a warning |
| 2 | Read table and column names from `context.Model` and build the SQL from them | Follows any future rename | Longer, harder-to-read SQL with hand-quoted identifiers, for a name that changed once |
| 3 | LINQ with NetTopologySuite's `IsWithinDistance` instead of raw SQL | EF Core generates the SQL from the model | `StartPoint` is `Coordinates` behind a value converter, which EF Core cannot translate spatial methods on; needs an NTS `Point` on the entity, which `CLAUDE.md` keeps out of Domain |
| 4 | Integration test that runs `GetNearbyAsync` against `postgis/postgis:16-3.4-alpine`, for example with Testcontainers | Catches any raw SQL that drifts from the schema, and checks the spatial query itself | A new test dependency and a Docker daemon wherever the tests run, including the Jenkins agents |

Option 4 adds to 1, 2 or 3 rather than replacing them.

## 5. Status

Open as of 2026-11-30. No workaround: API clients cannot get the nearby search, and no page depends on it.

2026-12-07: the one-line fix from [§5.1](#51-proposed-fix) is in `TrailRepository.GetNearbyAsync`. It is not yet
verified against PostgreSQL, and the test from option 4 is still missing.

### 5.1 Proposed fix

Option 1 with the test from option 4, as proposed after the 2026-11-28 run:

```diff
-                SELECT * FROM trails
+                SELECT * FROM "Trail"
```

After the fix, rebuild and redeploy the API image, repeat the `waves` run, and replace the readings in
[Monitoring §2.3 Normal traffic](../monitoring.md#23-normal-traffic).
