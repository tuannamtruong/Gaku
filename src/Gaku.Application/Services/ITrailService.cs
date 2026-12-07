using Gaku.Application.DTOs;
using Gaku.Domain.Enums;

namespace Gaku.Application.Services;

/// <summary>Reads, creates, updates and deletes hiking trails.</summary>
public interface ITrailService
{
    /// <summary>Returns the trail with the given <paramref name="id"/>, including its waypoints.</summary>
    /// <returns>The trail, or <c>null</c> if no trail has this ID.</returns>
    Task<TrailDto?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);

    /// <summary>Returns all trails, sorted by name.</summary>
    Task<IReadOnlyList<TrailSummaryDto>> GetAllAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Returns trails whose start point lies within <paramref name="radiusKm"/> of the given point, nearest first.
    /// </summary>
    /// <param name="latitude">Latitude in WGS-84 decimal degrees, -90 to 90.</param>
    /// <param name="longitude">Longitude in WGS-84 decimal degrees, -180 to 180.</param>
    /// <exception cref="ArgumentOutOfRangeException">
    /// <paramref name="latitude"/> or <paramref name="longitude"/> is out of range.
    /// </exception>
    Task<IReadOnlyList<TrailSummaryDto>> GetNearbyAsync(double latitude, double longitude, double radiusKm, CancellationToken cancellationToken = default);

    /// <summary>
    /// Returns trails whose name, description, country or region contains <paramref name="query"/>,
    /// ignoring case, sorted by name.
    /// </summary>
    Task<IReadOnlyList<TrailSummaryDto>> SearchAsync(string query, CancellationToken cancellationToken = default);

    /// <summary>Creates a trail from <paramref name="request"/> and saves it.</summary>
    /// <returns>The new trail with its generated ID.</returns>
    /// <exception cref="ArgumentException">
    /// The name, country or a tag is blank, the distance isn't positive, or a coordinate is out of range.
    /// </exception>
    Task<TrailDto> CreateAsync(CreateTrailRequest request, CancellationToken cancellationToken = default);

    /// <summary>Replaces the editable fields of the trail with the given <paramref name="id"/> and saves it.</summary>
    /// <exception cref="KeyNotFoundException">No trail has the given <paramref name="id"/>.</exception>
    /// <exception cref="ArgumentException">The name is blank or the distance isn't positive.</exception>
    Task UpdateAsync(Guid id, UpdateTrailRequest request, CancellationToken cancellationToken = default);

    /// <summary>
    /// Deletes the trail with the given <paramref name="id"/> and its waypoints; does nothing if no trail has this ID.
    /// </summary>
    Task DeleteAsync(Guid id, CancellationToken cancellationToken = default);
}

/// <summary>Data for a new trail; coordinates are in WGS-84 decimal degrees.</summary>
/// <param name="Tags">Tags to add, stored trimmed and lower-case without duplicates; <c>null</c> for none.</param>
public record CreateTrailRequest(
    string Name,
    string Description,
    DifficultyLevel Difficulty,
    double DistanceKm,
    int ElevationGainMeters,
    double StartLatitude,
    double StartLongitude,
    double EndLatitude,
    double EndLongitude,
    string Country,
    string Region,
    TrailType Type,
    IReadOnlyList<string>? Tags = null);

/// <summary>New values for the editable fields of a trail.</summary>
public record UpdateTrailRequest(
    string Name,
    string Description,
    DifficultyLevel Difficulty,
    double DistanceKm,
    int ElevationGainMeters);
