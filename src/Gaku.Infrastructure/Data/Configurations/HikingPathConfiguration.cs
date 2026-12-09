using Gaku.Domain.Entities;
using Gaku.Domain.ValueObjects;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using NtsGeometries = NetTopologySuite.Geometries;

namespace Gaku.Infrastructure.Data.Configurations;

/// <summary>
/// Maps <see cref="HikingPath"/> onto the <c>HikingPath</c> table, which the OSM import job fills.
/// </summary>
/// <remarks>
/// The table is partitioned by region (one partition per import, swapped in whole), which EF Core cannot model.
/// The migration <c>AddHikingPath</c> creates it with SQL, so the table is excluded from EF's own migrations.
/// The column names are the ones osm2pgsql writes, see <c>docker/osm-regionctl/hiking-path.lua</c>.
/// </remarks>
public class HikingPathConfiguration : IEntityTypeConfiguration<HikingPath>
{
    public void Configure(EntityTypeBuilder<HikingPath> builder)
    {
        builder.ToTable("HikingPath", t => t.ExcludeFromMigrations());
        builder.HasKey(p => new { p.Region, p.OsmId });

        builder.Property(p => p.Region).HasColumnName("region");
        builder.Property(p => p.OsmId).HasColumnName("osm_id");
        builder.Property(p => p.Name).HasColumnName("name");
        builder.Property(p => p.Surface).HasColumnName("surface");
        builder.Property(p => p.SacScale).HasColumnName("sac_scale");
        builder.Ignore(p => p.Difficulty);

        // A LineString stores (longitude, latitude) per GeoJSON convention: X = lon, Y = lat.
        builder.Property(p => p.Path)
            .HasConversion(
                path => new NtsGeometries.LineString(
                    path.Select(c => new NtsGeometries.Coordinate(c.Longitude, c.Latitude)).ToArray()) { SRID = 4326 },
                line => line.Coordinates.Select(c => new Coordinates(c.Y, c.X)).ToList(),
                new ValueComparer<IReadOnlyList<Coordinates>>(
                    (a, b) => a == null ? b == null : b != null && a.SequenceEqual(b),
                    path => path.Aggregate(0, (hash, c) => HashCode.Combine(hash, c.GetHashCode())),
                    path => path.ToList()))
            .HasColumnName("geom")
            .HasColumnType("geometry(LineString,4326)");
    }
}
