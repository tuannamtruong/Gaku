# osm-regionctl: how its files work together

`docker/osm-regionctl/` is the job that loads the hiking paths of one OSM region into `"HikingPath"`.  

## 1. Files

| File | Role | 
| --- | --- |
| `Dockerfile` | Environment for `osm-regionctl.sh` | 
| `osm-regionctl.sh` | Logic for handling the hiking paths (import, purge) | 
| `hiking-path.lua` | Tells osm2pgsql which ways are hiking paths and loads them into hiking_path_staging_<region> | 
| `swap.sql` | Turns the staging table into the partition `hiking_path_<region>`| 
| `purge.sql` | Drops the partition of one region or all | 

## 2. Import of one region

Example for importing `alps` region.

The region's data goes through these states:

| After | Table | Shape | Indexes | On the map |
| --- | --- | --- | --- | --- |
| osm2pgsql loads | `hiking_path_staging_alps` | osm2pgsql's, without `region` | GiST on `geom` | No |
| `swap.sql` reshapes, transaction still open | `hiking_path_staging_alps` | like `"HikingPath"`, with `region` | GiST on `geom`, primary key `(region, osm_id)` | No |
| `swap.sql` commits | `hiking_path_alps` | partition of `"HikingPath"` | the same two, adopted as the partition's part of the parent's indexes: none built | Yes |

```mermaid
sequenceDiagram
    participant C as docker
    box osm-regionctl container
        participant S as osm-regionctl.sh
        participant P as osm2pgsql + hiking-path.lua
        participant Q as psql + swap.sql
    end
    participant DB as PostgreSQL

    C->>S: import, OSM_EXTRACT_URL=.../alps-latest.osm.pbf
    S->>S: download the extract, keep only the hiking ways
    S->>P: filtered extract
    P->>DB: load hiking_path_staging_alps
    S->>Q: region=alps, max_bytes
    Q->>DB: one transaction: evict regions over the limit,<br/>swap the staging table in as hiking_path_alps
    S-->>C: exit 0, or 1 if the swap fails (section 3)
```

## 3. Failures and concurrency

- **osm2pgsql fails.** `set -e` ends the script without dropping the staging table. Whatever osm2pgsql left stays
  until the next import of the region, whose `--create` drops it. `hiking_path_alps` is not touched.
- **`swap.sql` refuses or fails.** The transaction rolls back, the script drops the staging table and exits 1.
- **Imports of different regions** load at the same time, each into its own staging table. Their swaps, and any purge,
  wait for each other on the advisory lock.
- **Two imports of the same region** share one staging table, and nothing stops them from running at the same time.