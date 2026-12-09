#!/usr/bin/env bash
# Import or purge the hiking paths of one OSM region into the "HikingPath" table.
#
# Usage:
#   osm-regionctl.sh [import]          download, filter and import the region of OSM_EXTRACT_URL
#   osm-regionctl.sh purge REGION      delete one region
#   osm-regionctl.sh purge --all       delete every region
#
# Environment:
#   ConnectionStrings__DefaultConnection    ADO.NET connection string, the same one the .NET apps use
#   OSM_EXTRACT_URL                         .osm.pbf extract, e.g. https://download.geofabrik.de/europe/alps-latest.osm.pbf
#   OSM_REGION              optional region name, lowercase letters, digits and _. Unset, it is the extract's file
#                           name: alps-latest.osm.pbf is alps, baden-wuerttemberg-latest.osm.pbf baden_wuerttemberg.
#                           Set it when two extracts share a file name, or for one not named <name>-latest.osm.pbf.
#   HIKING_PATH_MAX_BYTES   limit for all regions together, tables plus indexes (default 3 GiB)
#   WORK_DIR                scratch space for the download (default /work)
#
set -euo pipefail

readonly APP_DIR="$(cd "$(dirname "$0")" && pwd)"
readonly WORK_DIR="${WORK_DIR:-/work}"
readonly MAX_BYTES="${HIKING_PATH_MAX_BYTES:-3221225472}"
readonly USER_AGENT="gaku-osm-regionctl/1.0"

log() { printf '%s %s\n' "$(date -u +%Y-%m-%dT%H:%M:%SZ)" "$*"; }
fail() { log "ERROR: $*"; exit 1; }

# Exports libpq's PG* variables from the ADO.NET connection string, which psql and osm2pgsql both read.
# Values containing ';' are not supported.
export_libpq_env() {
    local connection_string="${ConnectionStrings__DefaultConnection:?ConnectionStrings__DefaultConnection is not set}"
    local pairs pair key value
    IFS=';' read -ra pairs <<< "$connection_string"
    for pair in "${pairs[@]}"; do
        [[ "$pair" == *=* ]] || continue
        key="$(tr -d '[:space:]' <<< "${pair%%=*}" | tr '[:upper:]' '[:lower:]')"
        value="${pair#*=}"
        case "$key" in
            host|server)          export PGHOST="$value" ;;
            port)                 export PGPORT="$value" ;;
            database)             export PGDATABASE="$value" ;;
            username|userid|user) export PGUSER="$value" ;;
            password)             export PGPASSWORD="$value" ;;
        esac
    done
    [[ -n "${PGHOST:-}" && -n "${PGDATABASE:-}" && -n "${PGUSER:-}" ]] \
        || fail "the connection string needs Host, Database and Username"
}

validate_region() {
    # The region becomes part of a table name (hiking_path_<region>), which PostgreSQL limits to 63 bytes.
    [[ "$1" =~ ^[a-z][a-z0-9_]{0,40}$ ]] || fail "invalid region '$1': use lowercase letters, digits and _"
    [[ "$1" != all ]] || fail "'all' cannot be a region: purge.sql takes it for every region"
}

# Prints the region of a <name>-latest.osm.pbf extract URL, with - turned into _. Fails for any other file name.
region_of_extract() {
    local file="${1##*/}"
    [[ "$file" == ?*-latest.osm.pbf ]] || return 1
    file="${file%-latest.osm.pbf}"
    printf '%s\n' "${file//-/_}"
}

drop_staging() {
    psql --quiet --no-psqlrc -c "DROP TABLE IF EXISTS hiking_path_staging_$1" || true
}

import_region() {
    local url="${OSM_EXTRACT_URL:?OSM_EXTRACT_URL is not set}"
    # Named after its extract, a region cannot end up holding another region's data.
    local region="${OSM_REGION:-}"
    if [[ -n "$region" ]]; then
        log "Region $region, from OSM_REGION"
    else
        region="$(region_of_extract "$url")" \
            || fail "no region name in '${url##*/}': set OSM_REGION, or use a <name>-latest.osm.pbf extract"
        log "Region $region, from the extract's file name"
    fi
    validate_region "$region"
    # hiking-path.lua reads the region from the environment.
    export OSM_REGION="$region"

    mkdir -p "$WORK_DIR"
    local raw="$WORK_DIR/$region.osm.pbf"
    local filtered="$WORK_DIR/$region-hiking.osm.pbf"
    # The paths are expanded now: the trap runs after this function returns, when its locals are gone.
    # Safe to inline, because validate_region allows only [a-z0-9_].
    trap "rm -f '$raw' '$filtered'" EXIT

    log "Downloading $url"
    curl --fail --location --silent --show-error --retry 3 --retry-delay 30 \
        --user-agent "$USER_AGENT" --output "$raw" "$url"
    log "Downloaded $(du -h "$raw" | cut -f1)"

    # Keeps OSM-ways tagged sac_scale or route=hiking, and route=hiking OSM-relations with their member OSM-ways,
    # plus the nodes of all those OSM-ways. hiking-path.lua narrows them down.
    log "Filtering hiking ways"
    osmium tags-filter --overwrite --output "$filtered" "$raw" w/sac_scale w/route=hiking r/route=hiking
    rm -f "$raw"
    log "Filtered to $(du -h "$filtered" | cut -f1)"

    log "Loading into hiking_path_staging_$region"
    osm2pgsql --create --output=flex --style="$APP_DIR/hiking-path.lua" "$filtered"
    rm -f "$filtered"

    log "Swapping region $region in (limit $MAX_BYTES bytes)"
    if ! psql --no-psqlrc -v region="$region" -v max_bytes="$MAX_BYTES" -f "$APP_DIR/swap.sql"; then
        drop_staging "$region"
        fail "the swap was refused or failed. Region $region keeps its previous data."
    fi
    log "Region $region imported"
}

purge() {
    local region="${1:-}"
    case "$region" in
        '')    fail "purge needs a region, or --all for every region" ;;
        --all) region=all ;;
        *)     validate_region "$region" ;;
    esac
    log "Purging $region"
    psql --no-psqlrc -v region="$region" -f "$APP_DIR/purge.sql"
}

main() {
    export_libpq_env
    case "${1:-import}" in
        import) import_region ;;
        purge)  purge "${2:-}" ;;
        *)      fail "unknown command '$1'. Use import, purge REGION or purge --all" ;;
    esac
}

main "$@"
