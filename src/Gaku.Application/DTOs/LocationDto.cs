namespace Gaku.Application.DTOs;

/// <summary>A place found by a Nominatim location search.</summary>
/// <param name="OsmType">OSM element type of the place: <c>node</c>, <c>way</c> or <c>relation</c>.</param>
/// <param name="Country">Country name, or empty if Nominatim returned none.</param>
/// <param name="Bounds">Area the place covers, or <c>null</c> if Nominatim returned none.</param>
public record LocationDto(
    long OsmId,
    string OsmType,
    string DisplayName,
    string Country,
    CoordinatesDto Location,
    BoundingBoxDto? Bounds);
