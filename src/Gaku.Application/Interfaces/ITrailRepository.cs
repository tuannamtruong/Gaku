using Gaku.Domain.Entities;
using Gaku.Domain.ValueObjects;

namespace Gaku.Application.Interfaces;

/// <summary>Persistence contract for <see cref="Trail"/> aggregate roots.</summary>
/// <remarks>Changes reach the database only when <see cref="IUnitOfWork.SaveChangesAsync"/> is called.</remarks>
public interface ITrailRepository
{
    /// <summary>Returns the trail with the given <paramref name="id"/>, including its waypoints.</summary>
    /// <returns>The trail, or <c>null</c> if not found.</returns>
    Task<Trail?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);

    /// <summary>Returns all trails with their waypoints, sorted by name.</summary>
    Task<IReadOnlyList<Trail>> GetAllAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Returns trails whose start point lies within <paramref name="radiusKm"/> of <paramref name="center"/>,
    /// nearest first. Waypoints aren't loaded.
    /// </summary>
    /// <remarks>Uses PostGIS <c>ST_DWithin</c> so the query can use the spatial index on the start point.</remarks>
    Task<IReadOnlyList<Trail>> GetNearbyAsync(Coordinates center, double radiusKm, CancellationToken cancellationToken = default);

    /// <summary>
    /// Returns trails whose name, description, country or region contains <paramref name="query"/>,
    /// ignoring case, sorted by name. Waypoints aren't loaded.
    /// </summary>
    Task<IReadOnlyList<Trail>> SearchAsync(string query, CancellationToken cancellationToken = default);

    /// <summary>Adds a new <paramref name="trail"/>.</summary>
    Task AddAsync(Trail trail, CancellationToken cancellationToken = default);

    /// <summary>Registers the changes made to an existing <paramref name="trail"/>.</summary>
    Task UpdateAsync(Trail trail, CancellationToken cancellationToken = default);

    /// <summary>Removes the trail with the given <paramref name="id"/>; does nothing if no trail has this ID.</summary>
    Task DeleteAsync(Guid id, CancellationToken cancellationToken = default);
}
