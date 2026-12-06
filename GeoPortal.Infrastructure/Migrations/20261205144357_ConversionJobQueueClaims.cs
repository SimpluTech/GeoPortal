using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GeoPortal.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class ConversionJobQueueClaims : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "AttemptCount",
                table: "ConversionJobs",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<string>(
                name: "FailureCode",
                table: "ConversionJobs",
                type: "character varying(64)",
                maxLength: 64,
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "FinishedAt",
                table: "ConversionJobs",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "LeaseExpiresAt",
                table: "ConversionJobs",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "LeaseToken",
                table: "ConversionJobs",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "NextAttemptAt",
                table: "ConversionJobs",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddCheckConstraint(
                name: "CK_ConversionJobs_AttemptCount",
                table: "ConversionJobs",
                sql: " \"AttemptCount\" >= 0 ");

            migrationBuilder.AddCheckConstraint(
                name: "CK_ConversionJobs_FailureCode",
                table: "ConversionJobs",
                sql: " \"FailureCode\" ~ '^[a-z][a-z0-9_]{0,63}$' ");

            migrationBuilder.AddCheckConstraint(
                name: "CK_ConversionJobs_LeasePair",
                table: "ConversionJobs",
                sql: "(\"LeaseToken\" IS NULL) = (\"LeaseExpiresAt\" IS NULL)");
            // Keep PostgreSQL expression and partial indexes in migration SQL.
            migrationBuilder.Sql("""
                CREATE INDEX "IX_ConversionJobs_PendingDue" ON "ConversionJobs"
                    ((COALESCE("NextAttemptAt", "CreatedAt")), "CreatedAt", "Id")
                    WHERE "Status" = 1;
                CREATE INDEX "IX_ConversionJobs_ProcessingExpiry" ON "ConversionJobs"
                    ("LeaseExpiresAt", "Id")
                    WHERE "Status" = 2 AND "LeaseExpiresAt" IS NOT NULL;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(name: "IX_ConversionJobs_PendingDue", table: "ConversionJobs");
            migrationBuilder.DropIndex(name: "IX_ConversionJobs_ProcessingExpiry", table: "ConversionJobs");

            migrationBuilder.DropCheckConstraint(
                name: "CK_ConversionJobs_AttemptCount",
                table: "ConversionJobs");

            migrationBuilder.DropCheckConstraint(
                name: "CK_ConversionJobs_FailureCode",
                table: "ConversionJobs");

            migrationBuilder.DropCheckConstraint(
                name: "CK_ConversionJobs_LeasePair",
                table: "ConversionJobs");

            migrationBuilder.DropColumn(
                name: "AttemptCount",
                table: "ConversionJobs");

            migrationBuilder.DropColumn(
                name: "FailureCode",
                table: "ConversionJobs");

            migrationBuilder.DropColumn(
                name: "FinishedAt",
                table: "ConversionJobs");

            migrationBuilder.DropColumn(
                name: "LeaseExpiresAt",
                table: "ConversionJobs");

            migrationBuilder.DropColumn(
                name: "LeaseToken",
                table: "ConversionJobs");

            migrationBuilder.DropColumn(
                name: "NextAttemptAt",
                table: "ConversionJobs");
        }
    }
}
