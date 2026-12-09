using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Gaku.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddHikingPath : Migration
    {
        /// <inheritdoc />
        /// <remarks>
        /// EF Core cannot model a partitioned table, so this migration is SQL. The OSM import job
        /// (docker/osm-regionctl) loads each region into its own table, then attaches it as a partition of
        /// "HikingPath". Swapping or evicting a region is then a partition swap or drop, which frees its
        /// disk space at once, instead of a DELETE that leaves dead rows behind.
        /// </remarks>
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                CREATE TABLE "HikingPath" (
                    region    text NOT NULL,
                    osm_id    bigint NOT NULL,
                    name      text NULL,
                    surface   text NULL,
                    sac_scale text NULL,
                    geom      geometry(LineString, 4326) NOT NULL,
                    CONSTRAINT "PK_HikingPath" PRIMARY KEY (region, osm_id)
                ) PARTITION BY LIST (region);

                CREATE INDEX "IX_HikingPath_geom" ON "HikingPath" USING gist (geom);

                CREATE TABLE "HikingPathRegion" (
                    region         text NOT NULL,
                    imported_at    timestamptz NOT NULL,
                    size_bytes     bigint NOT NULL,
                    path_count     bigint NOT NULL,
                    last_viewed_at timestamptz NOT NULL,
                    CONSTRAINT "PK_HikingPathRegion" PRIMARY KEY (region)
                );
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // Dropping the partitioned table drops every region partition with it.
            migrationBuilder.Sql("""
                DROP TABLE IF EXISTS "HikingPathRegion";
                DROP TABLE IF EXISTS "HikingPath";
                """);
        }
    }
}
