namespace Gaku.Application.DTOs;

/// <summary>Map display metadata with the OSM hiking paths around the map centre.</summary>
/// <param name="Zoom">Leaflet zoom level, 0–19.</param>
/// <param name="TileUrl">
/// OpenStreetMap tile URL template with <c>{s}</c>, <c>{z}</c>, <c>{x}</c> and <c>{y}</c> placeholders for Leaflet.
/// </param>
/// <param name="Bounds">Area of about one map tile around <paramref name="Center"/>.</param>
/// <param name="NearbyTrails">
/// OSM hiking paths that cross <paramref name="Bounds"/>; empty below zoom 10 or if the Overpass request fails.
/// </param>
public record MapInfoDto(
    CoordinatesDto Center,
    int Zoom,
    string TileUrl,
    BoundingBoxDto Bounds,
    IReadOnlyList<OsmTrailDataDto> NearbyTrails);

/// <summary>A hiking path from OpenStreetMap.</summary>
/// <param name="OsmId">ID of the OSM way.</param>
/// <param name="Name">The way's <c>name</c> tag, or <c>Trail {OsmId}</c> if it has none.</param>
/// <param name="Surface">Raw OSM <c>surface</c> tag, such as <c>gravel</c>, or <c>null</c> if not tagged.</param>
/// <param name="Difficulty">
/// Raw OSM <c>sac_scale</c> tag, such as <c>mountain_hiking</c>, or <c>null</c> if not tagged.
/// </param>
public record OsmTrailDataDto(
    long OsmId,
    string Name,
    string? Surface,
    string? Difficulty,
    IReadOnlyList<CoordinatesDto> Path);
