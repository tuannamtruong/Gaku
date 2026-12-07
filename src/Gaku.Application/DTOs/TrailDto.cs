using Gaku.Domain.Enums;

namespace Gaku.Application.DTOs;

/// <summary>A trail with all its details and waypoints.</summary>
/// <param name="CreatedAt">Creation time in UTC.</param>
/// <param name="UpdatedAt">Time of the last update in UTC, or <c>null</c> if the trail was never updated.</param>
public record TrailDto(
    Guid Id,
    string Name,
    string Description,
    DifficultyLevel Difficulty,
    double DistanceKm,
    int ElevationGainMeters,
    CoordinatesDto StartPoint,
    CoordinatesDto EndPoint,
    string Country,
    string Region,
    TrailType Type,
    IReadOnlyList<string> Tags,
    IReadOnlyList<WaypointDto> Waypoints,
    DateTime CreatedAt,
    DateTime? UpdatedAt);

/// <summary>Short form of a trail for lists and search results.</summary>
public record TrailSummaryDto(
    Guid Id,
    string Name,
    DifficultyLevel Difficulty,
    double DistanceKm,
    int ElevationGainMeters,
    CoordinatesDto StartPoint,
    string Country,
    string Region,
    TrailType Type,
    IReadOnlyList<string> Tags);
