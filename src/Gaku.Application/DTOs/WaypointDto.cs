namespace Gaku.Application.DTOs;

/// <summary>A named point along a trail.</summary>
/// <param name="ElevationMeters">Elevation above sea level, or <c>null</c> if unknown.</param>
/// <param name="Order">Position along the trail; lower values come first.</param>
public record WaypointDto(
    Guid Id,
    string Name,
    CoordinatesDto Location,
    double? ElevationMeters,
    string? Description,
    int Order);
