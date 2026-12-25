using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GeoPortal.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class ConversionJobKind : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "Kind",
                table: "ConversionJobs",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddCheckConstraint(
                name: "CK_ConversionJobs_Kind",
                table: "ConversionJobs",
                sql: "\"Kind\" = 0 OR (\"Kind\" = 1 AND \"SourceFormat\" = 'geojson' AND \"TargetFormat\" = 'dxf'\n    AND \"Status\" = 1 AND \"AttemptCount\" = 0 AND \"LeaseToken\" IS NULL\n    AND \"OutputFilePath\" IS NULL AND \"FinishedAt\" IS NULL)");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // Downgrading must never turn genuine requests into legacy synthetic jobs.
            migrationBuilder.Sql("""
                LOCK TABLE "ConversionJobs" IN ACCESS EXCLUSIVE MODE;
                DO $$
                BEGIN
                    IF EXISTS (SELECT 1 FROM "ConversionJobs" WHERE "Kind" <> 0) THEN
                        RAISE EXCEPTION 'Cannot remove job kind while genuine jobs exist';
                    END IF;
                END $$;
                """);

            migrationBuilder.DropCheckConstraint(
                name: "CK_ConversionJobs_Kind",
                table: "ConversionJobs");

            migrationBuilder.DropColumn(
                name: "Kind",
                table: "ConversionJobs");
        }
    }
}
