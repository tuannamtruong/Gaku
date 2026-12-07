using Gaku.Domain.Entities;
using Gaku.Application.Interfaces;
using Gaku.Domain.ValueObjects;
using Gaku.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace Gaku.Infrastructure.Repositories;

public class TrailRepository(GakuDbContext context) : ITrailRepository
{
    /// <inheritdoc/>
    public async Task<Trail?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default) =>
        await context.Trails
            .Include(t => t.Waypoints)
            .FirstOrDefaultAsync(t => t.Id == id, cancellationToken);

    /// <inheritdoc/>
    public async Task<IReadOnlyList<Trail>> GetAllAsync(CancellationToken cancellationToken = default) =>
        await context.Trails
            .Include(t => t.Waypoints)
            .OrderBy(t => t.Name)
            .ToListAsync(cancellationToken);

    /// <inheritdoc/>
    public async Task<IReadOnlyList<Trail>> GetNearbyAsync(
        Coordinates center, double radiusKm, CancellationToken cancellationToken = default)
    {
        // "Trail" is quoted because PostgreSQL folds unquoted identifiers to lowercase.
        // Distances on geography are in metres, hence radiusKm * 1000. ST_DWithin rather than a
        // filter on ST_Distance, so PostgreSQL can use the GIST index on start_point.
        return await context.Trails
            .FromSqlRaw("""
                SELECT * FROM "Trail"
                WHERE ST_DWithin(
                    start_point::geography,
                    ST_SetSRID(ST_MakePoint({0}, {1}), 4326)::geography,
                    {2}
                )
                ORDER BY ST_Distance(
                    start_point::geography,
                    ST_SetSRID(ST_MakePoint({0}, {1}), 4326)::geography
                )
                """, center.Longitude, center.Latitude, radiusKm * 1000)
            .ToListAsync(cancellationToken);
    }

    /// <inheritdoc/>
    public async Task<IReadOnlyList<Trail>> SearchAsync(string query, CancellationToken cancellationToken = default) =>
        await context.Trails
            .Where(t => EF.Functions.ILike(t.Name, $"%{query}%")
                     || EF.Functions.ILike(t.Description, $"%{query}%")
                     || EF.Functions.ILike(t.Country, $"%{query}%")
                     || EF.Functions.ILike(t.Region, $"%{query}%"))
            .OrderBy(t => t.Name)
            .ToListAsync(cancellationToken);

    /// <inheritdoc/>
    public async Task AddAsync(Trail trail, CancellationToken cancellationToken = default) =>
        await context.Trails.AddAsync(trail, cancellationToken);

    /// <inheritdoc/>
    public Task UpdateAsync(Trail trail, CancellationToken cancellationToken = default)
    {
        context.Trails.Update(trail);
        return Task.CompletedTask;
    }

    /// <inheritdoc/>
    public async Task DeleteAsync(Guid id, CancellationToken cancellationToken = default)
    {
        Trail? trail = await context.Trails.FindAsync([id], cancellationToken);
        if (trail is not null)
            context.Trails.Remove(trail);
    }
}
