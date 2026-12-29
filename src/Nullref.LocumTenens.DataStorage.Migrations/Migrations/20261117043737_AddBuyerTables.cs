using System;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Nullref.LocumTenens.DataStorage.Migrations.Migrations;

/// <summary>
/// Adds the hospital-level contract-labor table (one row per CMS provider number) and the nursing-home staffing table
/// (one row per home and quarter), the facility-level files of the CMS cost-report and Payroll-Based Journal sources.
/// </summary>
[DbContext(typeof(DataMigrationContext))]
[Migration("20261117043737_AddBuyerTables")]
public partial class AddBuyerTables : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "hospital_contract_labor",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                ccn = table.Column<string>(type: "character varying(6)", maxLength: 6, nullable: false, collation: "ci_collation"),
                name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false, collation: "ci_collation"),
                city = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true, collation: "ci_collation"),
                state_id = table.Column<Guid>(type: "uuid", nullable: false),
                county_fips = table.Column<string>(type: "character varying(5)", maxLength: 5, nullable: true, collation: "ci_collation"),
                rural_urban = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: true, collation: "ci_collation"),
                beds = table.Column<int>(type: "integer", nullable: true),
                ftes = table.Column<decimal>(type: "numeric(18,4)", nullable: true),
                contract_labor_direct_care = table.Column<decimal>(type: "numeric(18,4)", nullable: true),
                total_salaries = table.Column<decimal>(type: "numeric(18,4)", nullable: true),
                fiscal_year_begin = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                fiscal_year_end = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                created_by = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, collation: "ci_collation"),
                created_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                modified_by = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, collation: "ci_collation"),
                modified_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_hospital_contract_labor", x => x.id);
                table.ForeignKey(
                    name: "fk_hospital_contract_labor_state_state_id",
                    column: x => x.state_id,
                    principalTable: "state",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "nursing_home_staffing",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                provider_number = table.Column<string>(type: "character varying(6)", maxLength: 6, nullable: false, collation: "ci_collation"),
                name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false, collation: "ci_collation"),
                city = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true, collation: "ci_collation"),
                state_id = table.Column<Guid>(type: "uuid", nullable: false),
                county_fips = table.Column<string>(type: "character varying(5)", maxLength: 5, nullable: true, collation: "ci_collation"),
                quarter = table.Column<string>(type: "character varying(6)", maxLength: 6, nullable: false, collation: "ci_collation"),
                rn_hours = table.Column<decimal>(type: "numeric(18,4)", nullable: false),
                rn_contract_hours = table.Column<decimal>(type: "numeric(18,4)", nullable: false),
                lpn_hours = table.Column<decimal>(type: "numeric(18,4)", nullable: false),
                lpn_contract_hours = table.Column<decimal>(type: "numeric(18,4)", nullable: false),
                cna_hours = table.Column<decimal>(type: "numeric(18,4)", nullable: false),
                cna_contract_hours = table.Column<decimal>(type: "numeric(18,4)", nullable: false),
                resident_days = table.Column<decimal>(type: "numeric(18,4)", nullable: false),
                created_by = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, collation: "ci_collation"),
                created_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                modified_by = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, collation: "ci_collation"),
                modified_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_nursing_home_staffing", x => x.id);
                table.ForeignKey(
                    name: "fk_nursing_home_staffing_state_state_id",
                    column: x => x.state_id,
                    principalTable: "state",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateIndex(
            name: "ix_hospital_contract_labor_ccn",
            table: "hospital_contract_labor",
            column: "ccn",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ix_hospital_contract_labor_state_id",
            table: "hospital_contract_labor",
            column: "state_id");

        migrationBuilder.CreateIndex(
            name: "IX_HospitalContractLabor_Id",
            table: "hospital_contract_labor",
            column: "id");

        migrationBuilder.CreateIndex(
            name: "ix_nursing_home_staffing_provider_number_quarter",
            table: "nursing_home_staffing",
            columns: new[] { "provider_number", "quarter" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ix_nursing_home_staffing_state_id_quarter",
            table: "nursing_home_staffing",
            columns: new[] { "state_id", "quarter" });

        migrationBuilder.CreateIndex(
            name: "IX_NursingHomeStaffing_Id",
            table: "nursing_home_staffing",
            column: "id");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "hospital_contract_labor");

        migrationBuilder.DropTable(
            name: "nursing_home_staffing");
    }
}
