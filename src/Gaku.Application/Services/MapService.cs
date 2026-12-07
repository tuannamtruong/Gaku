using Gaku.Application.DTOs;
using Gaku.Application.Interfaces;
using Gaku.Domain.ValueObjects;

namespace Gaku.Application.Services;

/// <summary>Implements <see cref="IMapService"/> on top of <see cref="IOpenStreetMapService"/>.</summary>
public class MapService(IOpenStreetMapService osmService) : IMapService
{
    // Below zoom 10 the bounds hold too many paths for one request to the public Overpass server.
    private const int MinZoomForTrails = 10;

    /// <inheritdoc/>
    public async Task<MapInfoDto> GetMapInfoAsync(
        double latitude, double longitude, int zoom, CancellationToken cancellationToken = default)
    {
        var center = new Coordinates(latitude, longitude);
        MapInfo mapInfo = await osmService.GetMapInfoAsync(center, zoom, cancellationToken);
        IReadOnlyList<OsmTrailData> trails = zoom >= MinZoomForTrails
            ? await osmService.GetTrailsInBoundsAsync(mapInfo.Bounds, cancellationToken)
            : Array.Empty<OsmTrailData>();

        return new MapInfoDto(
            new CoordinatesDto(mapInfo.Center.Latitude, mapInfo.Center.Longitude),
            mapInfo.Zoom,
            mapInfo.TileUrl,
            new BoundingBoxDto(
                mapInfo.Bounds.MinLatitude, mapInfo.Bounds.MinLongitude,
                mapInfo.Bounds.MaxLatitude, mapInfo.Bounds.MaxLongitude),
            trails.Select(t => new OsmTrailDataDto(
                t.OsmId, t.Name, t.Surface, t.Difficulty,
                t.Path.Select(p => new CoordinatesDto(p.Latitude, p.Longitude)).ToList()
            )).ToList());
    }

    /// <inheritdoc/>
    public async Task<IReadOnlyList<LocationDto>> SearchLocationsAsync(
        string query, CancellationToken cancellationToken = default)
    {
        IReadOnlyList<NominatimResult> results = await osmService.SearchLocationsAsync(query, cancellationToken);

        return results.Select(r => new LocationDto(
            r.OsmId, r.OsmType, r.DisplayName, r.Country,
            new CoordinatesDto(r.Location.Latitude, r.Location.Longitude),
            r.Bounds is null ? null : new BoundingBoxDto(
                r.Bounds.MinLatitude, r.Bounds.MinLongitude,
                r.Bounds.MaxLatitude, r.Bounds.MaxLongitude)
        )).ToList();
    }
}
