-- Tells osm2pgsql which OSM-ways are hiking paths and loads them into hiking_path_staging_<region>.
--
-- osm2pgsql reads all OSM-ways before any OSM-relation, so it runs in two stages:
--   Stage 1  process_way loads the OSM-ways that is_hiking_way matches. Most OSM-ways of a hiking route carry only
--            highway=* and are skipped. Then, for each hiking route OSM-relation, select_relation_members returns
--            its member OSM-ways.
--   Stage 2  process_way gets those member OSM-ways again and loads the ones with highway=*: a route can also
--            include a ferry or an aerial way.

local region = os.getenv('OSM_REGION')
if not region or not region:match('^[a-z][a-z0-9_]*$') then
    error('OSM_REGION must be set to lowercase letters, digits and _')
end

-- Must match "HikingPath" minus region: swap.sql attaches this table as the region's partition.
local staging = osm2pgsql.define_table({
    name = 'hiking_path_staging_' .. region,
    ids = { type = 'way', id_column = 'osm_id' },
    columns = {
        { column = 'name',      type = 'text' },
        { column = 'surface',   type = 'text' },
        { column = 'sac_scale', type = 'text' },
        { column = 'geom',      type = 'linestring', projection = 4326, not_null = true },
    },
})

-- Whether an OSM-way is a hiking path. Must match w/sac_scale and w/route=hiking of the osmium tags-filter in
-- osm-regionctl.sh.
local function is_hiking_way(tags)
    if (tags.highway == 'path' or tags.highway == 'track') and tags.sac_scale then
        return true
    end
    return tags.route == 'hiking'
end

-- Whether an OSM-relation is a hiking route. Must match r/route=hiking of the osmium tags-filter in osm-regionctl.sh.
local function is_hiking_route(tags)
    return tags.type == 'route' and tags.route == 'hiking'
end

-- Stage 1 and 2
function osm2pgsql.process_way(object)
    local on_route = osm2pgsql.stage == 2 and object.tags.highway ~= nil
    if not (on_route or is_hiking_way(object.tags)) then
        return
    end

    staging:insert({
        name = object.tags.name,
        surface = object.tags.surface,
        sac_scale = object.tags.sac_scale,
        geom = object:as_linestring(),
    })
end

-- Stage 1
function osm2pgsql.select_relation_members(relation)
    if is_hiking_route(relation.tags) then
        return { ways = osm2pgsql.way_member_ids(relation) }
    end
end

-- Must: osm2pgsql calls select_relation_members only if the style defines process_relation.
function osm2pgsql.process_relation(object)
end
