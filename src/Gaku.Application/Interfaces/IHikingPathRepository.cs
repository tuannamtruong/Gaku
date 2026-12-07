using Gaku.Domain.Entities;

namespace Gaku.Application.Interfaces;

/// <summary>
/// Read access to the hiking paths the OSM import job stores per region, and to the bookkeeping
/// of those regions.
/// </summary>
public interface IHikingPathRepository
{
    /// <summary>
    /// Returns at most <paramref name="maxCount"/> paths that intersect <paramref name="bounds"/>, longest first.
    /// </summary>
    /// <param name="bounds">The visible map area, in WGS-84 decimal degrees.</param>
    /// <param name="simplifyToleranceDegrees">
    /// Points closer than this to the simplified line are dropped, so a path carries no more detail than
    /// the zoom level can show. 0 returns the stored line unchanged.
    /// </param>
    /// <param name="maxCount">The most paths to return.</param>
    /// <param name="cancellationToken">A token to cancel the query.</param>
    Task<IReadOnlyList<HikingPath>> GetInBoundsAsync(
        BoundingBox bounds, double simplifyToleranceDegrees, int maxCount,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Records that <paramref name="regions"/> were shown on the map. The import job evicts the region
    /// viewed least recently when a new import would exceed the storage limit.
    /// </summary>
    /// <param name="regions">
    /// Region names as in <see cref="HikingPath.Region"/>; an empty collection writes nothing.
    /// </param>
    /// <remarks>Writes at most once per region and hour, so calling it on every map move stays cheap.</remarks>
    Task MarkRegionsViewedAsync(IReadOnlyCollection<string> regions, CancellationToken cancellationToken = default);

    /// <summary>Returns every imported region, for monitoring.</summary>
    Task<IReadOnlyList<HikingPathRegion>> GetRegionsAsync(CancellationToken cancellationToken = default);
}

/// <summary>One imported region, as recorded by the OSM import job.</summary>
/// <param name="Region">The region name, for example <c>alps</c>.</param>
/// <param name="ImportedAt">When the last successful import of this region finished (UTC).</param>
/// <param name="SizeBytes">Disk space of the region's table and indexes at import time.</param>
/// <param name="PathCount">Number of paths imported.</param>
/// <param name="LastViewedAt">When the map last showed a path of this region (UTC).</param>
public record HikingPathRegion(
    string Region,
    DateTime ImportedAt,
    long SizeBytes,
    long PathCount,
    DateTime LastViewedAt);
