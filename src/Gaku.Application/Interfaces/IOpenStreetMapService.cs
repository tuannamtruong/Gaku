using Gaku.Domain.ValueObjects;

namespace Gaku.Application.Interfaces;

/// <summary>Facade over the OpenStreetMap services Nominatim (geocoding) and Overpass (trail data).</summary>
public interface IOpenStreetMapService
{
    /// <summary>Builds the tile URL template and bounds for a map centred on <paramref name="center"/>.</summary>
    /// <param name="zoom">Leaflet zoom level, 0–19.</param>
    Task<MapInfo> GetMapInfoAsync(Coordinates center, int zoom, CancellationToken cancellationToken = default);

    /// <summary>Geocodes <paramref name="query"/> with Nominatim.</summary>
    /// <returns>At most 10 matching locations, or an empty list if the Nominatim request fails.</returns>
    /// <remarks>
    /// Nominatim allows one request per second. This method doesn't throttle, so callers must keep to that limit.
    /// </remarks>
    Task<IReadOnlyList<NominatimResult>> SearchLocationsAsync(string query, CancellationToken cancellationToken = default);

    /// <summary>
    /// Fetches hiking paths within <paramref name="bounds"/> from the Overpass API
    /// (<c>highway=path/track</c> with <c>sac_scale</c> or <c>route=hiking</c>).
    /// </summary>
    /// <param name="bounds">The map area to search, in WGS-84 decimal degrees.</param>
    /// <param name="cancellationToken">A token to cancel the request.</param>
    /// <returns>
    /// One OSM trail per matching way whose path has at least two points,
    /// or an empty list if the Overpass request fails.
    /// </returns>
    Task<IReadOnlyList<OsmTrailData>> GetTrailsInBoundsAsync(BoundingBox bounds, CancellationToken cancellationToken = default);
}

/// <summary>Map display metadata returned by <see cref="IOpenStreetMapService.GetMapInfoAsync"/>.</summary>
/// <param name="Zoom">Leaflet zoom level, 0–19.</param>
/// <param name="TileUrl">
/// OpenStreetMap tile URL template with <c>{s}</c>, <c>{z}</c>, <c>{x}</c> and <c>{y}</c> placeholders for Leaflet.
/// </param>
/// <param name="Bounds">Area of about one map tile around <paramref name="Center"/>.</param>
public record MapInfo(
    Coordinates Center,
    int Zoom,
    string TileUrl,
    BoundingBox Bounds);

/// <summary>A single geocoding result from the Nominatim <c>/search</c> endpoint.</summary>
/// <param name="OsmType">OSM element type of the place: <c>node</c>, <c>way</c> or <c>relation</c>.</param>
/// <param name="Country">Country name, or empty if Nominatim returned none.</param>
/// <param name="Bounds">Area the place covers, or <c>null</c> if Nominatim returned none.</param>
public record NominatimResult(
    long OsmId,
    string OsmType,
    string DisplayName,
    string Country,
    Coordinates Location,
    BoundingBox? Bounds);

/// <summary>Raw trail geometry and tags of an OSM way retrieved from the Overpass API.</summary>
/// <param name="OsmId">ID of the OSM way.</param>
/// <param name="Name">The way's <c>name</c> tag, or <c>Trail {OsmId}</c> if it has none.</param>
/// <param name="Surface">Raw OSM <c>surface</c> tag, such as <c>gravel</c>, or <c>null</c> if not tagged.</param>
/// <param name="Difficulty">
/// Raw OSM <c>sac_scale</c> tag, such as <c>mountain_hiking</c>, or <c>null</c> if not tagged.
/// </param>
public record OsmTrailData(
    long OsmId,
    string Name,
    string? Surface,
    string? Difficulty,
    IReadOnlyList<Coordinates> Path);

/// <summary>Axis-aligned geographic bounding box expressed in WGS-84 decimal degrees.</summary>
public record BoundingBox(
    double MinLatitude,
    double MinLongitude,
    double MaxLatitude,
    double MaxLongitude);
