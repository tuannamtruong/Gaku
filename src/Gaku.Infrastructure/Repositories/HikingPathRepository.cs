using Gaku.Application.Interfaces;
using Gaku.Domain.Entities;
using Gaku.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace Gaku.Infrastructure.Repositories;

public class HikingPathRepository(GakuDbContext context) : IHikingPathRepository
{
    /// <inheritdoc/>
    public async Task<IReadOnlyList<HikingPath>> GetInBoundsAsync(
        BoundingBox bounds, double simplifyToleranceDegrees, int maxCount,
        CancellationToken cancellationToken = default) =>
        // ST_Intersects uses the GIST index on geom. Longest first, so a capped result keeps the paths
        // that shape the view, and short connector paths are the ones left out.
        await context.HikingPaths
            .FromSqlRaw("""
                SELECT region, osm_id, name, surface, sac_scale,
                       CASE WHEN {4} > 0 THEN ST_SimplifyPreserveTopology(geom, {4}) ELSE geom END AS geom
                FROM "HikingPath"
                WHERE ST_Intersects(geom, ST_MakeEnvelope({0}, {1}, {2}, {3}, 4326))
                ORDER BY ST_Length(geom) DESC
                LIMIT {5}
                """,
                bounds.MinLongitude, bounds.MinLatitude, bounds.MaxLongitude, bounds.MaxLatitude,
                simplifyToleranceDegrees, maxCount)
            .AsNoTracking()
            .ToListAsync(cancellationToken);

    /// <inheritdoc/>
    public async Task MarkRegionsViewedAsync(
        IReadOnlyCollection<string> regions, CancellationToken cancellationToken = default)
    {
        if (regions.Count == 0) return;

        await context.Database.ExecuteSqlRawAsync("""
            UPDATE "HikingPathRegion" SET last_viewed_at = now()
            WHERE region = ANY({0}) AND last_viewed_at < now() - interval '1 hour'
            """,
            [regions.ToArray()], cancellationToken);
    }

    /// <inheritdoc/>
    public async Task<IReadOnlyList<HikingPathRegion>> GetRegionsAsync(CancellationToken cancellationToken = default)
    {
        List<RegionRow> rows = await context.Database
            .SqlQueryRaw<RegionRow>("""
                SELECT region AS "Region", imported_at AS "ImportedAt", size_bytes AS "SizeBytes",
                       path_count AS "PathCount", last_viewed_at AS "LastViewedAt"
                FROM "HikingPathRegion"
                ORDER BY region
                """)
            .ToListAsync(cancellationToken);

        return rows
            .Select(r => new HikingPathRegion(r.Region, r.ImportedAt, r.SizeBytes, r.PathCount, r.LastViewedAt))
            .ToList();
    }

    private sealed class RegionRow
    {
        public string Region { get; set; } = string.Empty;
        public DateTime ImportedAt { get; set; }
        public long SizeBytes { get; set; }
        public long PathCount { get; set; }
        public DateTime LastViewedAt { get; set; }
    }
}
