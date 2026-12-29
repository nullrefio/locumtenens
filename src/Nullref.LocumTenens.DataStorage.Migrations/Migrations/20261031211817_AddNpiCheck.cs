using System;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Nullref.LocumTenens.DataStorage.Migrations.Migrations;

/// <inheritdoc />
[DbContext(typeof(DataMigrationContext))]
[Migration("20261031211817_AddNpiCheck")]
public partial class AddNpiCheck : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<int>(
            name: "npi_check_status",
            table: "clinician",
            type: "integer",
            nullable: false,
            defaultValue: 0);

        migrationBuilder.AddColumn<DateTime>(
            name: "npi_checked_at",
            table: "clinician",
            type: "timestamp with time zone",
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "npi_registry_specialty",
            table: "clinician",
            type: "character varying(120)",
            maxLength: 120,
            nullable: true,
            collation: "ci_collation");

        migrationBuilder.AddColumn<string>(
            name: "npi_registry_state",
            table: "clinician",
            type: "character varying(2)",
            maxLength: 2,
            nullable: true,
            collation: "ci_collation");

        migrationBuilder.CreateTable(
            name: "npi_market_snapshot",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                registry_slug = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false, collation: "ci_collation"),
                state = table.Column<string>(type: "character varying(2)", maxLength: 2, nullable: false, collation: "ci_collation"),
                payload = table.Column<string>(type: "text", nullable: false, collation: "ci_collation"),
                refreshed_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                created_by = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, collation: "ci_collation"),
                created_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                modified_by = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, collation: "ci_collation"),
                modified_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_npi_market_snapshot", x => x.id);
            });

        migrationBuilder.CreateIndex(
            name: "ix_npi_market_snapshot_registry_slug_state",
            table: "npi_market_snapshot",
            columns: new[] { "registry_slug", "state" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_NpiMarketSnapshot_Id",
            table: "npi_market_snapshot",
            column: "id");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "npi_market_snapshot");

        migrationBuilder.DropColumn(
            name: "npi_check_status",
            table: "clinician");

        migrationBuilder.DropColumn(
            name: "npi_checked_at",
            table: "clinician");

        migrationBuilder.DropColumn(
            name: "npi_registry_specialty",
            table: "clinician");

        migrationBuilder.DropColumn(
            name: "npi_registry_state",
            table: "clinician");
    }
}
