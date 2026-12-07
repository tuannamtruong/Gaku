using Gaku.Application.DTOs;

namespace Gaku.Application.Services;

/// <summary>Provides map metadata, OSM hiking paths and place search for the map view.</summary>
public interface IMapService
{
    /// <summary>Returns map metadata and the OSM hiking paths around the given map centre.</summary>
    /// <param name="latitude">Latitude of the map centre in WGS-84 decimal degrees, -90 to 90.</param>
    /// <param name="longitude">Longitude of the map centre in WGS-84 decimal degrees, -180 to 180.</param>
    /// <param name="zoom">Leaflet zoom level, 0–19. Hiking paths are loaded only from zoom 10 up.</param>
    /// <exception cref="ArgumentOutOfRangeException">
    /// <paramref name="latitude"/> or <paramref name="longitude"/> is out of range.
    /// </exception>
    Task<MapInfoDto> GetMapInfoAsync(double latitude, double longitude, int zoom, CancellationToken cancellationToken = default);

    /// <summary>Searches places matching <paramref name="query"/> with Nominatim.</summary>
    /// <returns>At most 10 locations, or an empty list if the Nominatim request fails.</returns>
    /// <remarks>
    /// Nominatim allows one request per second and this method doesn't throttle, so don't call it per keystroke.
    /// </remarks>
    Task<IReadOnlyList<LocationDto>> SearchLocationsAsync(string query, CancellationToken cancellationToken = default);
}
