using System;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Nullref.LocumTenens.DataStorage.Migrations.Migrations;

/// <inheritdoc />
[DbContext(typeof(DataMigrationContext))]
[Migration("20261117032828_AddJobCountyFips")]
public partial class AddJobCountyFips : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>(
            name: "county_fips",
            table: "job",
            type: "character varying(5)",
            maxLength: 5,
            nullable: true,
            collation: "ci_collation");

        migrationBuilder.CreateTable(
            name: "county_profile",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                county_fips = table.Column<string>(type: "character varying(5)", maxLength: 5, nullable: false, collation: "ci_collation"),
                name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false, collation: "ci_collation"),
                state_id = table.Column<Guid>(type: "uuid", nullable: false),
                population = table.Column<int>(type: "integer", nullable: true),
                latitude = table.Column<double>(type: "numeric(18,4)", nullable: true),
                longitude = table.Column<double>(type: "numeric(18,4)", nullable: true),
                cbsa_code = table.Column<string>(type: "character varying(5)", maxLength: 5, nullable: true, collation: "ci_collation"),
                median_gross_rent = table.Column<int>(type: "integer", nullable: true),
                median_household_income = table.Column<int>(type: "integer", nullable: true),
                created_by = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, collation: "ci_collation"),
                created_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                modified_by = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, collation: "ci_collation"),
                modified_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_county_profile", x => x.id);
                table.ForeignKey(
                    name: "fk_county_profile_state_state_id",
                    column: x => x.state_id,
                    principalTable: "state",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "shortage_area_county",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                county_fips = table.Column<string>(type: "character varying(5)", maxLength: 5, nullable: false, collation: "ci_collation"),
                state_id = table.Column<Guid>(type: "uuid", nullable: false),
                discipline = table.Column<int>(type: "integer", nullable: false),
                max_score = table.Column<int>(type: "integer", nullable: true),
                has_geographic = table.Column<bool>(type: "boolean", nullable: false),
                rural_status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true, collation: "ci_collation"),
                designation_count = table.Column<int>(type: "integer", nullable: false),
                designated_population = table.Column<int>(type: "integer", nullable: true),
                created_by = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, collation: "ci_collation"),
                created_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                modified_by = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, collation: "ci_collation"),
                modified_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_shortage_area_county", x => x.id);
                table.ForeignKey(
                    name: "fk_shortage_area_county_state_state_id",
                    column: x => x.state_id,
                    principalTable: "state",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateIndex(
            name: "ix_job_county_fips",
            table: "job",
            column: "county_fips");

        migrationBuilder.CreateIndex(
            name: "ix_county_profile_county_fips",
            table: "county_profile",
            column: "county_fips",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ix_county_profile_state_id",
            table: "county_profile",
            column: "state_id");

        migrationBuilder.CreateIndex(
            name: "IX_CountyProfile_Id",
            table: "county_profile",
            column: "id");

        migrationBuilder.CreateIndex(
            name: "ix_shortage_area_county_county_fips_discipline",
            table: "shortage_area_county",
            columns: new[] { "county_fips", "discipline" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ix_shortage_area_county_state_id_discipline",
            table: "shortage_area_county",
            columns: new[] { "state_id", "discipline" });

        migrationBuilder.CreateIndex(
            name: "IX_ShortageAreaCounty_Id",
            table: "shortage_area_county",
            column: "id");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "county_profile");

        migrationBuilder.DropTable(
            name: "shortage_area_county");

        migrationBuilder.DropIndex(
            name: "ix_job_county_fips",
            table: "job");

        migrationBuilder.DropColumn(
            name: "county_fips",
            table: "job");
    }
}
