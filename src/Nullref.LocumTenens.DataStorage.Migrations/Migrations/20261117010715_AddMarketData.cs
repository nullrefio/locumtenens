using System;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Nullref.LocumTenens.DataStorage.Migrations.Migrations;

/// <inheritdoc />
[DbContext(typeof(DataMigrationContext))]
[Migration("20261117010715_AddMarketData")]
public partial class AddMarketData : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "hospital_contract_labor_state",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                state_id = table.Column<Guid>(type: "uuid", nullable: false),
                report_count = table.Column<int>(type: "integer", nullable: false),
                reports_with_salaries = table.Column<int>(type: "integer", nullable: false),
                reports_with_contract_labor = table.Column<int>(type: "integer", nullable: false),
                contract_labor_direct_care = table.Column<decimal>(type: "numeric(18,4)", nullable: false),
                total_salaries = table.Column<decimal>(type: "numeric(18,4)", nullable: false),
                contract_labor_on_salaried_reports = table.Column<decimal>(type: "numeric(18,4)", nullable: false),
                created_by = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, collation: "ci_collation"),
                created_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                modified_by = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, collation: "ci_collation"),
                modified_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_hospital_contract_labor_state", x => x.id);
                table.ForeignKey(
                    name: "fk_hospital_contract_labor_state_state_state_id",
                    column: x => x.state_id,
                    principalTable: "state",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "market_data_source",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                key = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false, collation: "ci_collation"),
                name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false, collation: "ci_collation"),
                publisher = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false, collation: "ci_collation"),
                url = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false, collation: "ci_collation"),
                licence = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false, collation: "ci_collation"),
                as_of = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false, collation: "ci_collation"),
                row_count = table.Column<int>(type: "integer", nullable: false),
                created_by = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, collation: "ci_collation"),
                created_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                modified_by = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, collation: "ci_collation"),
                modified_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_market_data_source", x => x.id);
            });

        migrationBuilder.CreateTable(
            name: "nursing_home_staffing_state",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                state_id = table.Column<Guid>(type: "uuid", nullable: false),
                quarter = table.Column<string>(type: "character varying(6)", maxLength: 6, nullable: false, collation: "ci_collation"),
                home_count = table.Column<int>(type: "integer", nullable: false),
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
                table.PrimaryKey("pk_nursing_home_staffing_state", x => x.id);
                table.ForeignKey(
                    name: "fk_nursing_home_staffing_state_state_state_id",
                    column: x => x.state_id,
                    principalTable: "state",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "occupation_wage",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                state_id = table.Column<Guid>(type: "uuid", nullable: true),
                soc_code = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false, collation: "ci_collation"),
                title = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false, collation: "ci_collation"),
                employment = table.Column<int>(type: "integer", nullable: true),
                hourly_p25 = table.Column<decimal>(type: "numeric(18,4)", nullable: true),
                hourly_median = table.Column<decimal>(type: "numeric(18,4)", nullable: true),
                hourly_p75 = table.Column<decimal>(type: "numeric(18,4)", nullable: true),
                annual_p25 = table.Column<decimal>(type: "numeric(18,4)", nullable: true),
                annual_median = table.Column<decimal>(type: "numeric(18,4)", nullable: true),
                annual_p75 = table.Column<decimal>(type: "numeric(18,4)", nullable: true),
                median_note = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: true, collation: "ci_collation"),
                year = table.Column<int>(type: "integer", nullable: false),
                created_by = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, collation: "ci_collation"),
                created_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                modified_by = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, collation: "ci_collation"),
                modified_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_occupation_wage", x => x.id);
                table.ForeignKey(
                    name: "fk_occupation_wage_state_state_id",
                    column: x => x.state_id,
                    principalTable: "state",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "postings_index",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                sector = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: false, collation: "ci_collation"),
                series = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false, collation: "ci_collation"),
                date = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                index_value = table.Column<decimal>(type: "numeric(18,4)", nullable: false),
                created_by = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, collation: "ci_collation"),
                created_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                modified_by = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, collation: "ci_collation"),
                modified_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_postings_index", x => x.id);
            });

        migrationBuilder.CreateTable(
            name: "price_parity",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                state_id = table.Column<Guid>(type: "uuid", nullable: true),
                year = table.Column<int>(type: "integer", nullable: false),
                all_items = table.Column<decimal>(type: "numeric(18,4)", nullable: true),
                goods = table.Column<decimal>(type: "numeric(18,4)", nullable: true),
                housing = table.Column<decimal>(type: "numeric(18,4)", nullable: true),
                utilities = table.Column<decimal>(type: "numeric(18,4)", nullable: true),
                other_services = table.Column<decimal>(type: "numeric(18,4)", nullable: true),
                created_by = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, collation: "ci_collation"),
                created_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                modified_by = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, collation: "ci_collation"),
                modified_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_price_parity", x => x.id);
                table.ForeignKey(
                    name: "fk_price_parity_state_state_id",
                    column: x => x.state_id,
                    principalTable: "state",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "workforce_projection",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                state_id = table.Column<Guid>(type: "uuid", nullable: true),
                profession = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false, collation: "ci_collation"),
                rurality = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false, collation: "ci_collation"),
                year = table.Column<int>(type: "integer", nullable: false),
                supply = table.Column<decimal>(type: "numeric(18,4)", nullable: true),
                demand = table.Column<decimal>(type: "numeric(18,4)", nullable: true),
                adequacy = table.Column<decimal>(type: "numeric(18,4)", nullable: true),
                created_by = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, collation: "ci_collation"),
                created_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                modified_by = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, collation: "ci_collation"),
                modified_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_workforce_projection", x => x.id);
                table.ForeignKey(
                    name: "fk_workforce_projection_state_state_id",
                    column: x => x.state_id,
                    principalTable: "state",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateIndex(
            name: "ix_hospital_contract_labor_state_state_id",
            table: "hospital_contract_labor_state",
            column: "state_id",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_HospitalContractLaborState_Id",
            table: "hospital_contract_labor_state",
            column: "id");

        migrationBuilder.CreateIndex(
            name: "ix_market_data_source_key",
            table: "market_data_source",
            column: "key",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_MarketDataSource_Id",
            table: "market_data_source",
            column: "id");

        migrationBuilder.CreateIndex(
            name: "ix_nursing_home_staffing_state_quarter_state_id",
            table: "nursing_home_staffing_state",
            columns: new[] { "quarter", "state_id" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ix_nursing_home_staffing_state_state_id",
            table: "nursing_home_staffing_state",
            column: "state_id");

        migrationBuilder.CreateIndex(
            name: "IX_NursingHomeStaffingState_Id",
            table: "nursing_home_staffing_state",
            column: "id");

        migrationBuilder.CreateIndex(
            name: "ix_occupation_wage_soc_code_year_state_id",
            table: "occupation_wage",
            columns: new[] { "soc_code", "year", "state_id" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ix_occupation_wage_state_id",
            table: "occupation_wage",
            column: "state_id");

        migrationBuilder.CreateIndex(
            name: "IX_OccupationWage_Id",
            table: "occupation_wage",
            column: "id");

        migrationBuilder.CreateIndex(
            name: "ix_postings_index_sector_series_date",
            table: "postings_index",
            columns: new[] { "sector", "series", "date" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_PostingsIndex_Id",
            table: "postings_index",
            column: "id");

        migrationBuilder.CreateIndex(
            name: "ix_price_parity_state_id",
            table: "price_parity",
            column: "state_id");

        migrationBuilder.CreateIndex(
            name: "ix_price_parity_year_state_id",
            table: "price_parity",
            columns: new[] { "year", "state_id" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_PriceParity_Id",
            table: "price_parity",
            column: "id");

        migrationBuilder.CreateIndex(
            name: "ix_workforce_projection_profession_rurality_year_state_id",
            table: "workforce_projection",
            columns: new[] { "profession", "rurality", "year", "state_id" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ix_workforce_projection_state_id",
            table: "workforce_projection",
            column: "state_id");

        migrationBuilder.CreateIndex(
            name: "IX_WorkforceProjection_Id",
            table: "workforce_projection",
            column: "id");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "hospital_contract_labor_state");

        migrationBuilder.DropTable(
            name: "market_data_source");

        migrationBuilder.DropTable(
            name: "nursing_home_staffing_state");

        migrationBuilder.DropTable(
            name: "occupation_wage");

        migrationBuilder.DropTable(
            name: "postings_index");

        migrationBuilder.DropTable(
            name: "price_parity");

        migrationBuilder.DropTable(
            name: "workforce_projection");
    }
}
