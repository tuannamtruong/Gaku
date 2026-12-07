# Glossary

Terms used when Gaku turns Overpass data into trails on the map. For the query itself see [osm-integration.md](osm-integration.md).

## 1. Terms

The table follows the order in which the data is built, and each term comes after the terms it depends on.

| Term | Meaning | In code |
| --- | --- | --- |
| OSM extract | The OSM data of one area, cut out of the whole OSM database as a downloadable file, e.g. Geofabrik's `alps-latest.osm.pbf`. The OSM import job reads one extract per region. | `HikingPath.Region` (the extract's name, e.g. `alps`) |
| Overpass node | An OSM element with an ID and a latitude/longitude. It carries no tags in our response (`out skel`). | `OverpassElement` with `Type == "node"` |
| Overpass way | An OSM element with an ID, tags, and an ordered list of node IDs. It has no coordinates of its own. | `OverpassElement` with `Type == "way"` |
| SAC grade | How hard a path's terrain is, on the hiking scale of the Swiss Alpine Club (SAC): T1 (marked path, easy) to T6 (difficult alpine hiking, often unmarked, with climbing). OSM stores it in a way's `sac_scale` tag as a name: `hiking` (T1), `mountain_hiking` (T2), `demanding_mountain_hiking` (T3), `alpine_hiking` (T4), `demanding_alpine_hiking` (T5), `difficult_alpine_hiking` (T6), plus OSM's own `strolling` below T1. Gaku maps strolling and T1 to Easy, T2 to Moderate, T3 to Hard, T4 to T6 to Expert. | `HikingPath.SacScale` (raw tag), `HikingPath.DifficultyFromSacScale` (→ `DifficultyLevel`), `OsmTrailData.Difficulty` (raw tag) |
| Point | One latitude/longitude pair, built from an Overpass node. | `Coordinates` |
| Path | The ordered points of one OSM trail, in the order the way lists its node IDs. | `OsmTrailData.Path` |
| OSM trail | A hiking trail read from Overpass and shown on the map; never stored in the database. | `OsmTrailData`, `OsmTrailDataDto` |
| Trail | A trail stored in Gaku's database, with its own waypoints. Unrelated to Overpass data. | `Trail` (domain entity) |
| Waypoint | A named stop on a stored trail. Not an OSM node. | `Waypoint` (domain entity) |

## 2. How the terms relate

```
Overpass response
├── node {id, lat, lon}              ──►  point
└── way  {id, tags, nodes: [id, …]}  ──►  OSM trail
                                            └── path: one point per node ID found in the response
```

- One way becomes at most one OSM trail; `OsmTrailData.OsmId` is the way's ID.
- Each node ID in a way becomes one point of the path, if that node is in the response. Missing IDs are skipped, so a
  path can be shorter than the way's node list.
- One node can belong to several ways, e.g. at a junction, so the same point can appear in several paths.
- A way whose path ends up with fewer than two points is dropped: the map draws a path as a line, and a line needs two
  points.

## 3. Words to use in docs and comments

| Write | Instead of | Why |
| --- | --- | --- |
| way, node | trail, point | Only while talking about the raw Overpass response, before conversion. |
| OSM trail | trail | Plain "trail" means the domain `Trail` entity. |
| point | node, coordinate | After conversion the path holds `Coordinates`, not nodes. |
| path | line, geometry, route | Matches `OsmTrailData.Path`; "route" is an OSM tag value and "line" is how the map draws it. |
| node | waypoint | `Waypoint` is a domain entity with a name and an order. |