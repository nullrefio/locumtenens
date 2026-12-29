using System;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Nullref.LocumTenens.DataStorage.Migrations.Migrations;

/// <inheritdoc />
[DbContext(typeof(DataMigrationContext))]
[Migration("20261002210500_AddHirehubIntegration")]
public partial class AddHirehubIntegration : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<bool>(
            name: "is_site_admin",
            table: "facility_user",
            type: "boolean",
            nullable: false,
            defaultValue: false);

        migrationBuilder.CreateTable(
            name: "hirehub_connection",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                encrypted_api_token = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true, collation: "ci_collation"),
                token_hint = table.Column<string>(type: "character varying(8)", maxLength: 8, nullable: true, collation: "ci_collation"),
                is_enabled = table.Column<bool>(type: "boolean", nullable: false),
                token_saved_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                saved_by_facility_user_id = table.Column<Guid>(type: "uuid", nullable: true),
                created_by = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, collation: "ci_collation"),
                created_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                modified_by = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, collation: "ci_collation"),
                modified_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_hirehub_connection", x => x.id);
            });

        migrationBuilder.CreateTable(
            name: "hirehub_sync_run",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                status = table.Column<int>(type: "integer", nullable: false),
                requested_by_facility_user_id = table.Column<Guid>(type: "uuid", nullable: true),
                since = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                started_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                finished_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                stage = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: true, collation: "ci_collation"),
                result_json = table.Column<string>(type: "text", nullable: true, collation: "ci_collation"),
                message = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true, collation: "ci_collation"),
                created_by = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, collation: "ci_collation"),
                created_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                modified_by = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, collation: "ci_collation"),
                modified_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_hirehub_sync_run", x => x.id);
            });

        migrationBuilder.CreateIndex(
            name: "IX_HirehubConnection_Id",
            table: "hirehub_connection",
            column: "id");

        migrationBuilder.CreateIndex(
            name: "ix_hirehub_sync_run_status",
            table: "hirehub_sync_run",
            column: "status");

        migrationBuilder.CreateIndex(
            name: "IX_HirehubSyncRun_Id",
            table: "hirehub_sync_run",
            column: "id");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "hirehub_connection");

        migrationBuilder.DropTable(
            name: "hirehub_sync_run");

        migrationBuilder.DropColumn(
            name: "is_site_admin",
            table: "facility_user");
    }
}
