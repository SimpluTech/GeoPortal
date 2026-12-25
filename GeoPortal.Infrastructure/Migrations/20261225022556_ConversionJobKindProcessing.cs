using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GeoPortal.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class ConversionJobKindProcessing : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_ConversionJobs_Kind",
                table: "ConversionJobs");

            migrationBuilder.AddCheckConstraint(
                name: "CK_ConversionJobs_Kind",
                table: "ConversionJobs",
                sql: "\"Kind\" = 0 OR (\"Kind\" = 1 AND \"SourceFormat\" = 'geojson' AND \"TargetFormat\" = 'dxf'\n    AND \"Status\" IN (1, 2, 4) AND \"OutputFilePath\" IS NULL)");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // Never restore the stricter check over genuine rows that have been claimed, failed or leased.
            migrationBuilder.Sql("""
                LOCK TABLE "ConversionJobs" IN ACCESS EXCLUSIVE MODE;
                DO $$
                BEGIN
                    IF EXISTS (SELECT 1 FROM "ConversionJobs" WHERE "Kind" <> 0 AND NOT
                        ("Status" = 1 AND "AttemptCount" = 0 AND "LeaseToken" IS NULL
                            AND "OutputFilePath" IS NULL AND "FinishedAt" IS NULL)) THEN
                        RAISE EXCEPTION 'Cannot restore the M4.1 job kind check while processed genuine jobs exist';
                    END IF;
                END $$;
                """);

            migrationBuilder.DropCheckConstraint(
                name: "CK_ConversionJobs_Kind",
                table: "ConversionJobs");

            migrationBuilder.AddCheckConstraint(
                name: "CK_ConversionJobs_Kind",
                table: "ConversionJobs",
                sql: "\"Kind\" = 0 OR (\"Kind\" = 1 AND \"SourceFormat\" = 'geojson' AND \"TargetFormat\" = 'dxf'\n    AND \"Status\" = 1 AND \"AttemptCount\" = 0 AND \"LeaseToken\" IS NULL\n    AND \"OutputFilePath\" IS NULL AND \"FinishedAt\" IS NULL)");
        }
    }
}
