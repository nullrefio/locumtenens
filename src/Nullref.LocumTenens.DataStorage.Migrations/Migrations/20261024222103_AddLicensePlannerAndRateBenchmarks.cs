using System;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Nullref.LocumTenens.DataStorage.Migrations.Migrations;

/// <inheritdoc />
[DbContext(typeof(DataMigrationContext))]
[Migration("20261024222103_AddLicensePlannerAndRateBenchmarks")]
public partial class AddLicensePlannerAndRateBenchmarks : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "clinician_license_plan",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                clinician_id = table.Column<Guid>(type: "uuid", nullable: false),
                target_state_id = table.Column<Guid>(type: "uuid", nullable: false),
                discipline_id = table.Column<Guid>(type: "uuid", nullable: false),
                path = table.Column<int>(type: "integer", nullable: false),
                note = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true, collation: "ci_collation"),
                target_date = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                created_by = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, collation: "ci_collation"),
                created_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                modified_by = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, collation: "ci_collation"),
                modified_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_clinician_license_plan", x => x.id);
                table.ForeignKey(
                    name: "fk_clinician_license_plan_clinician_clinician_id",
                    column: x => x.clinician_id,
                    principalTable: "clinician",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "fk_clinician_license_plan_discipline_discipline_id",
                    column: x => x.discipline_id,
                    principalTable: "discipline",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "fk_clinician_license_plan_state_target_state_id",
                    column: x => x.target_state_id,
                    principalTable: "state",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "gsa_per_diem_rate",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                fiscal_year = table.Column<int>(type: "integer", nullable: false),
                state_id = table.Column<Guid>(type: "uuid", nullable: true),
                destination = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false, collation: "ci_collation"),
                county = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true, collation: "ci_collation"),
                season_begin = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                season_end = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                lodging_nightly = table.Column<int>(type: "integer", nullable: false),
                meals_daily = table.Column<int>(type: "integer", nullable: false),
                source_url = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false, collation: "ci_collation"),
                as_of_date = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                created_by = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, collation: "ci_collation"),
                created_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                modified_by = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, collation: "ci_collation"),
                modified_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_gsa_per_diem_rate", x => x.id);
                table.ForeignKey(
                    name: "fk_gsa_per_diem_rate_state_state_id",
                    column: x => x.state_id,
                    principalTable: "state",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "licensure_compact",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                code = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false, collation: "ci_collation"),
                name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false, collation: "ci_collation"),
                kind = table.Column<int>(type: "integer", nullable: false),
                description = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true, collation: "ci_collation"),
                official_url = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false, collation: "ci_collation"),
                source_url = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false, collation: "ci_collation"),
                as_of_date = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                created_by = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, collation: "ci_collation"),
                created_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                modified_by = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, collation: "ci_collation"),
                modified_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_licensure_compact", x => x.id);
            });

        migrationBuilder.CreateTable(
            name: "pay_rate_snapshot",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                snapshot_date = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                specialty_id = table.Column<Guid>(type: "uuid", nullable: true),
                discipline_id = table.Column<Guid>(type: "uuid", nullable: true),
                state_id = table.Column<Guid>(type: "uuid", nullable: true),
                comp_unit = table.Column<int>(type: "integer", nullable: false),
                posting_count = table.Column<int>(type: "integer", nullable: false),
                p25 = table.Column<decimal>(type: "numeric(18,4)", nullable: false),
                median = table.Column<decimal>(type: "numeric(18,4)", nullable: false),
                p75 = table.Column<decimal>(type: "numeric(18,4)", nullable: false),
                created_by = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, collation: "ci_collation"),
                created_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                modified_by = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, collation: "ci_collation"),
                modified_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_pay_rate_snapshot", x => x.id);
                table.ForeignKey(
                    name: "fk_pay_rate_snapshot_discipline_discipline_id",
                    column: x => x.discipline_id,
                    principalTable: "discipline",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "fk_pay_rate_snapshot_specialty_specialty_id",
                    column: x => x.specialty_id,
                    principalTable: "specialty",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "fk_pay_rate_snapshot_state_state_id",
                    column: x => x.state_id,
                    principalTable: "state",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "state_licensing_requirement",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                state_id = table.Column<Guid>(type: "uuid", nullable: false),
                discipline_id = table.Column<Guid>(type: "uuid", nullable: false),
                board_name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false, collation: "ci_collation"),
                board_url = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false, collation: "ci_collation"),
                application_fee_usd = table.Column<decimal>(type: "numeric(18,4)", nullable: true),
                typical_processing_days_low = table.Column<int>(type: "integer", nullable: true),
                typical_processing_days_high = table.Column<int>(type: "integer", nullable: true),
                temporary_license_available = table.Column<bool>(type: "boolean", nullable: true),
                requires_jurisprudence_exam = table.Column<bool>(type: "boolean", nullable: true),
                requires_fingerprints = table.Column<bool>(type: "boolean", nullable: true),
                notes = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true, collation: "ci_collation"),
                source_url = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false, collation: "ci_collation"),
                as_of_date = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                created_by = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, collation: "ci_collation"),
                created_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                modified_by = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, collation: "ci_collation"),
                modified_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_state_licensing_requirement", x => x.id);
                table.ForeignKey(
                    name: "fk_state_licensing_requirement_discipline_discipline_id",
                    column: x => x.discipline_id,
                    principalTable: "discipline",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "fk_state_licensing_requirement_state_state_id",
                    column: x => x.state_id,
                    principalTable: "state",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "licensure_compact_discipline",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                licensure_compact_id = table.Column<Guid>(type: "uuid", nullable: false),
                discipline_id = table.Column<Guid>(type: "uuid", nullable: false),
                created_by = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, collation: "ci_collation"),
                created_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                modified_by = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, collation: "ci_collation"),
                modified_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_licensure_compact_discipline", x => x.id);
                table.ForeignKey(
                    name: "fk_licensure_compact_discipline_discipline_discipline_id",
                    column: x => x.discipline_id,
                    principalTable: "discipline",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "fk_licensure_compact_discipline_licensure_compact_licensure_co",
                    column: x => x.licensure_compact_id,
                    principalTable: "licensure_compact",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "licensure_compact_member",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                licensure_compact_id = table.Column<Guid>(type: "uuid", nullable: false),
                state_id = table.Column<Guid>(type: "uuid", nullable: false),
                status = table.Column<int>(type: "integer", nullable: false),
                effective_date = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                notes = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true, collation: "ci_collation"),
                source_url = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false, collation: "ci_collation"),
                as_of_date = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                created_by = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, collation: "ci_collation"),
                created_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                modified_by = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, collation: "ci_collation"),
                modified_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_licensure_compact_member", x => x.id);
                table.ForeignKey(
                    name: "fk_licensure_compact_member_licensure_compact_licensure_compac",
                    column: x => x.licensure_compact_id,
                    principalTable: "licensure_compact",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "fk_licensure_compact_member_state_state_id",
                    column: x => x.state_id,
                    principalTable: "state",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateIndex(
            name: "ix_clinician_license_plan_clinician_id",
            table: "clinician_license_plan",
            column: "clinician_id");

        migrationBuilder.CreateIndex(
            name: "ix_clinician_license_plan_clinician_id_target_state_id_discipl",
            table: "clinician_license_plan",
            columns: new[] { "clinician_id", "target_state_id", "discipline_id" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ix_clinician_license_plan_discipline_id",
            table: "clinician_license_plan",
            column: "discipline_id");

        migrationBuilder.CreateIndex(
            name: "ix_clinician_license_plan_target_state_id",
            table: "clinician_license_plan",
            column: "target_state_id");

        migrationBuilder.CreateIndex(
            name: "IX_ClinicianLicensePlan_Id",
            table: "clinician_license_plan",
            column: "id");

        migrationBuilder.CreateIndex(
            name: "ix_gsa_per_diem_rate_fiscal_year_state_id",
            table: "gsa_per_diem_rate",
            columns: new[] { "fiscal_year", "state_id" });

        migrationBuilder.CreateIndex(
            name: "ix_gsa_per_diem_rate_state_id",
            table: "gsa_per_diem_rate",
            column: "state_id");

        migrationBuilder.CreateIndex(
            name: "IX_GsaPerDiemRate_Id",
            table: "gsa_per_diem_rate",
            column: "id");

        migrationBuilder.CreateIndex(
            name: "ix_licensure_compact_code",
            table: "licensure_compact",
            column: "code",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_LicensureCompact_Id",
            table: "licensure_compact",
            column: "id");

        migrationBuilder.CreateIndex(
            name: "ix_licensure_compact_discipline_discipline_id",
            table: "licensure_compact_discipline",
            column: "discipline_id");

        migrationBuilder.CreateIndex(
            name: "ix_licensure_compact_discipline_licensure_compact_id",
            table: "licensure_compact_discipline",
            column: "licensure_compact_id");

        migrationBuilder.CreateIndex(
            name: "ix_licensure_compact_discipline_licensure_compact_id_disciplin",
            table: "licensure_compact_discipline",
            columns: new[] { "licensure_compact_id", "discipline_id" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_LicensureCompactDiscipline_Id",
            table: "licensure_compact_discipline",
            column: "id");

        migrationBuilder.CreateIndex(
            name: "ix_licensure_compact_member_licensure_compact_id",
            table: "licensure_compact_member",
            column: "licensure_compact_id");

        migrationBuilder.CreateIndex(
            name: "ix_licensure_compact_member_licensure_compact_id_state_id",
            table: "licensure_compact_member",
            columns: new[] { "licensure_compact_id", "state_id" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ix_licensure_compact_member_state_id",
            table: "licensure_compact_member",
            column: "state_id");

        migrationBuilder.CreateIndex(
            name: "IX_LicensureCompactMember_Id",
            table: "licensure_compact_member",
            column: "id");

        migrationBuilder.CreateIndex(
            name: "ix_pay_rate_snapshot_discipline_id_state_id_comp_unit",
            table: "pay_rate_snapshot",
            columns: new[] { "discipline_id", "state_id", "comp_unit" });

        migrationBuilder.CreateIndex(
            name: "ix_pay_rate_snapshot_snapshot_date",
            table: "pay_rate_snapshot",
            column: "snapshot_date");

        migrationBuilder.CreateIndex(
            name: "ix_pay_rate_snapshot_snapshot_date_discipline_id_specialty_id_",
            table: "pay_rate_snapshot",
            columns: new[] { "snapshot_date", "discipline_id", "specialty_id", "state_id", "comp_unit" },
            unique: true)
            .Annotation("Npgsql:NullsDistinct", false);

        migrationBuilder.CreateIndex(
            name: "ix_pay_rate_snapshot_specialty_id_state_id_comp_unit",
            table: "pay_rate_snapshot",
            columns: new[] { "specialty_id", "state_id", "comp_unit" });

        migrationBuilder.CreateIndex(
            name: "ix_pay_rate_snapshot_state_id",
            table: "pay_rate_snapshot",
            column: "state_id");

        migrationBuilder.CreateIndex(
            name: "IX_PayRateSnapshot_Id",
            table: "pay_rate_snapshot",
            column: "id");

        migrationBuilder.CreateIndex(
            name: "ix_state_licensing_requirement_discipline_id",
            table: "state_licensing_requirement",
            column: "discipline_id");

        migrationBuilder.CreateIndex(
            name: "ix_state_licensing_requirement_state_id",
            table: "state_licensing_requirement",
            column: "state_id");

        migrationBuilder.CreateIndex(
            name: "ix_state_licensing_requirement_state_id_discipline_id",
            table: "state_licensing_requirement",
            columns: new[] { "state_id", "discipline_id" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_StateLicensingRequirement_Id",
            table: "state_licensing_requirement",
            column: "id");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "clinician_license_plan");

        migrationBuilder.DropTable(
            name: "gsa_per_diem_rate");

        migrationBuilder.DropTable(
            name: "licensure_compact_discipline");

        migrationBuilder.DropTable(
            name: "licensure_compact_member");

        migrationBuilder.DropTable(
            name: "pay_rate_snapshot");

        migrationBuilder.DropTable(
            name: "state_licensing_requirement");

        migrationBuilder.DropTable(
            name: "licensure_compact");
    }
}
