using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Nullref.LocumTenens.DataStorage.Migrations.Migrations;

/// <inheritdoc />
[DbContext(typeof(DataMigrationContext))]
[Migration("20260923223248_InitialCreate")]
public partial class InitialCreate : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AlterDatabase()
            .Annotation("Npgsql:CollationDefinition:ci_collation", "en-u-ks-primary,en-u-ks-primary,icu,False");

        migrationBuilder.CreateTable(
            name: "discipline",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                code = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false, collation: "ci_collation"),
                name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false, collation: "ci_collation"),
                long_name = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false, collation: "ci_collation"),
                slug = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false, collation: "ci_collation"),
                sort_order = table.Column<int>(type: "integer", nullable: false),
                is_featured = table.Column<bool>(type: "boolean", nullable: false),
                created_by = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, collation: "ci_collation"),
                created_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                modified_by = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, collation: "ci_collation"),
                modified_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_discipline", x => x.id);
            });

        migrationBuilder.CreateTable(
            name: "job_type",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false, collation: "ci_collation"),
                slug = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false, collation: "ci_collation"),
                sort_order = table.Column<int>(type: "integer", nullable: false),
                created_by = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, collation: "ci_collation"),
                created_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                modified_by = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, collation: "ci_collation"),
                modified_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_job_type", x => x.id);
            });

        migrationBuilder.CreateTable(
            name: "news_article",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                title = table.Column<string>(type: "character varying(400)", maxLength: 400, nullable: false, collation: "ci_collation"),
                slug = table.Column<string>(type: "character varying(450)", maxLength: 450, nullable: false, collation: "ci_collation"),
                summary = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true, collation: "ci_collation"),
                text = table.Column<string>(type: "jsonb", nullable: false),
                post_date = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                source_url = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true, collation: "ci_collation"),
                is_published = table.Column<bool>(type: "boolean", nullable: false),
                created_by = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, collation: "ci_collation"),
                created_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                modified_by = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, collation: "ci_collation"),
                modified_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_news_article", x => x.id);
            });

        migrationBuilder.CreateTable(
            name: "region",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false, collation: "ci_collation"),
                slug = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false, collation: "ci_collation"),
                sort_order = table.Column<int>(type: "integer", nullable: false),
                created_by = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, collation: "ci_collation"),
                created_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                modified_by = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, collation: "ci_collation"),
                modified_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_region", x => x.id);
            });

        migrationBuilder.CreateTable(
            name: "specialty",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                discipline_id = table.Column<Guid>(type: "uuid", nullable: false),
                name = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false, collation: "ci_collation"),
                slug = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false, collation: "ci_collation"),
                demand_weight = table.Column<int>(type: "integer", nullable: false),
                is_featured = table.Column<bool>(type: "boolean", nullable: false),
                created_by = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, collation: "ci_collation"),
                created_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                modified_by = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, collation: "ci_collation"),
                modified_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_specialty", x => x.id);
                table.ForeignKey(
                    name: "fk_specialty_discipline_discipline_id",
                    column: x => x.discipline_id,
                    principalTable: "discipline",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "state",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false, collation: "ci_collation"),
                abbr = table.Column<string>(type: "character varying(2)", maxLength: 2, nullable: false, collation: "ci_collation"),
                slug = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false, collation: "ci_collation"),
                region_id = table.Column<Guid>(type: "uuid", nullable: false),
                is_job_location = table.Column<bool>(type: "boolean", nullable: false),
                created_by = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, collation: "ci_collation"),
                created_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                modified_by = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, collation: "ci_collation"),
                modified_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_state", x => x.id);
                table.ForeignKey(
                    name: "fk_state_region_region_id",
                    column: x => x.region_id,
                    principalTable: "region",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "clinician",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                first_name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false, collation: "ci_collation"),
                last_name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false, collation: "ci_collation"),
                slug = table.Column<string>(type: "character varying(250)", maxLength: 250, nullable: false, collation: "ci_collation"),
                email = table.Column<string>(type: "character varying(254)", maxLength: 254, nullable: false, collation: "ci_collation"),
                password_hash = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false, collation: "ci_collation"),
                city = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true, collation: "ci_collation"),
                state_id = table.Column<Guid>(type: "uuid", nullable: true),
                postal_code = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true, collation: "ci_collation"),
                phone_home = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true, collation: "ci_collation"),
                phone_mobile = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true, collation: "ci_collation"),
                headline = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true, collation: "ci_collation"),
                discipline_id = table.Column<Guid>(type: "uuid", nullable: true),
                specialty_id = table.Column<Guid>(type: "uuid", nullable: true),
                years_experience = table.Column<int>(type: "integer", nullable: true),
                npi_number = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true, collation: "ci_collation"),
                dea_number = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true, collation: "ci_collation"),
                fcvs_reference = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: true, collation: "ci_collation"),
                medicaid_number = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: true, collation: "ci_collation"),
                visa_type = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: true, collation: "ci_collation"),
                has_green_card = table.Column<bool>(type: "boolean", nullable: false),
                is_board_certified = table.Column<bool>(type: "boolean", nullable: false),
                is_board_eligible = table.Column<bool>(type: "boolean", nullable: false),
                resume_summary = table.Column<string>(type: "text", nullable: true, collation: "ci_collation"),
                linked_in_url = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true, collation: "ci_collation"),
                licensed_state_abbrs = table.Column<string>(type: "jsonb", nullable: true),
                available_from = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                is_open_to_work = table.Column<bool>(type: "boolean", nullable: false),
                is_active = table.Column<bool>(type: "boolean", nullable: false),
                last_login_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                created_by = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, collation: "ci_collation"),
                created_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                modified_by = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, collation: "ci_collation"),
                modified_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_clinician", x => x.id);
                table.ForeignKey(
                    name: "fk_clinician_discipline_discipline_id",
                    column: x => x.discipline_id,
                    principalTable: "discipline",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "fk_clinician_specialty_specialty_id",
                    column: x => x.specialty_id,
                    principalTable: "specialty",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "fk_clinician_state_state_id",
                    column: x => x.state_id,
                    principalTable: "state",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "facility",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                name = table.Column<string>(type: "character varying(250)", maxLength: 250, nullable: false, collation: "ci_collation"),
                slug = table.Column<string>(type: "character varying(250)", maxLength: 250, nullable: false, collation: "ci_collation"),
                city = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true, collation: "ci_collation"),
                state_id = table.Column<Guid>(type: "uuid", nullable: true),
                setting = table.Column<string>(type: "character varying(250)", maxLength: 250, nullable: true, collation: "ci_collation"),
                website_url = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true, collation: "ci_collation"),
                phone = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true, collation: "ci_collation"),
                bed_count = table.Column<int>(type: "integer", nullable: true),
                about = table.Column<string>(type: "text", nullable: true, collation: "ci_collation"),
                is_active = table.Column<bool>(type: "boolean", nullable: false),
                created_by = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, collation: "ci_collation"),
                created_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                modified_by = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, collation: "ci_collation"),
                modified_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_facility", x => x.id);
                table.ForeignKey(
                    name: "fk_facility_state_state_id",
                    column: x => x.state_id,
                    principalTable: "state",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "clinician_document",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                clinician_id = table.Column<Guid>(type: "uuid", nullable: false),
                document_type = table.Column<int>(type: "integer", nullable: false),
                file_name = table.Column<string>(type: "character varying(260)", maxLength: 260, nullable: false, collation: "ci_collation"),
                file_extension = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false, collation: "ci_collation"),
                content_type = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: true, collation: "ci_collation"),
                content = table.Column<byte[]>(type: "bytea", nullable: false),
                byte_count = table.Column<long>(type: "bigint", nullable: false),
                content_hash = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: true, collation: "ci_collation"),
                is_current = table.Column<bool>(type: "boolean", nullable: false),
                is_parsed = table.Column<bool>(type: "boolean", nullable: false),
                parsed_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                parser_version = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, collation: "ci_collation"),
                used_ocr = table.Column<bool>(type: "boolean", nullable: false),
                parse_elapsed_milliseconds = table.Column<int>(type: "integer", nullable: true),
                parsed_item_count = table.Column<int>(type: "integer", nullable: false),
                parse_warnings = table.Column<string>(type: "jsonb", nullable: true),
                plain_text = table.Column<string>(type: "text", nullable: true, collation: "ci_collation"),
                created_by = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, collation: "ci_collation"),
                created_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                modified_by = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, collation: "ci_collation"),
                modified_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_clinician_document", x => x.id);
                table.ForeignKey(
                    name: "fk_clinician_document_clinician_clinician_id",
                    column: x => x.clinician_id,
                    principalTable: "clinician",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "saved_search",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                clinician_id = table.Column<Guid>(type: "uuid", nullable: false),
                name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false, collation: "ci_collation"),
                query_json = table.Column<string>(type: "text", nullable: false, collation: "ci_collation"),
                alerts_enabled = table.Column<bool>(type: "boolean", nullable: false),
                last_run_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                last_match_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                created_by = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, collation: "ci_collation"),
                created_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                modified_by = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, collation: "ci_collation"),
                modified_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_saved_search", x => x.id);
                table.ForeignKey(
                    name: "fk_saved_search_clinician_clinician_id",
                    column: x => x.clinician_id,
                    principalTable: "clinician",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "facility_user",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                first_name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false, collation: "ci_collation"),
                last_name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false, collation: "ci_collation"),
                email = table.Column<string>(type: "character varying(254)", maxLength: 254, nullable: false, collation: "ci_collation"),
                password_hash = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false, collation: "ci_collation"),
                facility_id = table.Column<Guid>(type: "uuid", nullable: false),
                role = table.Column<int>(type: "integer", nullable: false),
                job_title = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: true, collation: "ci_collation"),
                city = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true, collation: "ci_collation"),
                state_id = table.Column<Guid>(type: "uuid", nullable: true),
                postal_code = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true, collation: "ci_collation"),
                phone_office = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true, collation: "ci_collation"),
                phone_mobile = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true, collation: "ci_collation"),
                is_active = table.Column<bool>(type: "boolean", nullable: false),
                invited_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                accepted_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                last_login_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                created_by = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, collation: "ci_collation"),
                created_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                modified_by = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, collation: "ci_collation"),
                modified_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_facility_user", x => x.id);
                table.ForeignKey(
                    name: "fk_facility_user_facility_facility_id",
                    column: x => x.facility_id,
                    principalTable: "facility",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "fk_facility_user_state_state_id",
                    column: x => x.state_id,
                    principalTable: "state",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "clinician_achievement",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                created_by = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, collation: "ci_collation"),
                created_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                modified_by = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, collation: "ci_collation"),
                modified_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                clinician_id = table.Column<Guid>(type: "uuid", nullable: false),
                clinician_document_id = table.Column<Guid>(type: "uuid", nullable: true),
                auto_generated = table.Column<bool>(type: "boolean", nullable: false),
                sort_order = table.Column<int>(type: "integer", nullable: false),
                text = table.Column<string>(type: "text", nullable: false, collation: "ci_collation"),
                institution = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true, collation: "ci_collation"),
                url = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true, collation: "ci_collation"),
                start_date = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                end_date = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                city = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true, collation: "ci_collation"),
                state_name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true, collation: "ci_collation"),
                country = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true, collation: "ci_collation"),
                postal_code = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true, collation: "ci_collation")
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_clinician_achievement", x => x.id);
                table.ForeignKey(
                    name: "fk_clinician_achievement_clinician_clinician_id",
                    column: x => x.clinician_id,
                    principalTable: "clinician",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "fk_clinician_achievement_clinician_document_clinician_document",
                    column: x => x.clinician_document_id,
                    principalTable: "clinician_document",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "clinician_award",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                created_by = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, collation: "ci_collation"),
                created_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                modified_by = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, collation: "ci_collation"),
                modified_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                clinician_id = table.Column<Guid>(type: "uuid", nullable: false),
                clinician_document_id = table.Column<Guid>(type: "uuid", nullable: true),
                auto_generated = table.Column<bool>(type: "boolean", nullable: false),
                sort_order = table.Column<int>(type: "integer", nullable: false),
                text = table.Column<string>(type: "text", nullable: false, collation: "ci_collation"),
                institution = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true, collation: "ci_collation"),
                url = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true, collation: "ci_collation"),
                start_date = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                end_date = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                city = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true, collation: "ci_collation"),
                state_name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true, collation: "ci_collation"),
                country = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true, collation: "ci_collation"),
                postal_code = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true, collation: "ci_collation")
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_clinician_award", x => x.id);
                table.ForeignKey(
                    name: "fk_clinician_award_clinician_clinician_id",
                    column: x => x.clinician_id,
                    principalTable: "clinician",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "fk_clinician_award_clinician_document_clinician_document_id",
                    column: x => x.clinician_document_id,
                    principalTable: "clinician_document",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "clinician_certification",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                created_by = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, collation: "ci_collation"),
                created_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                modified_by = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, collation: "ci_collation"),
                modified_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                clinician_id = table.Column<Guid>(type: "uuid", nullable: false),
                clinician_document_id = table.Column<Guid>(type: "uuid", nullable: true),
                auto_generated = table.Column<bool>(type: "boolean", nullable: false),
                sort_order = table.Column<int>(type: "integer", nullable: false),
                text = table.Column<string>(type: "text", nullable: false, collation: "ci_collation"),
                institution = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true, collation: "ci_collation"),
                url = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true, collation: "ci_collation"),
                start_date = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                end_date = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                city = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true, collation: "ci_collation"),
                state_name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true, collation: "ci_collation"),
                country = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true, collation: "ci_collation"),
                postal_code = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true, collation: "ci_collation")
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_clinician_certification", x => x.id);
                table.ForeignKey(
                    name: "fk_clinician_certification_clinician_clinician_id",
                    column: x => x.clinician_id,
                    principalTable: "clinician",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "fk_clinician_certification_clinician_document_clinician_docume",
                    column: x => x.clinician_document_id,
                    principalTable: "clinician_document",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "clinician_committee",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                created_by = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, collation: "ci_collation"),
                created_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                modified_by = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, collation: "ci_collation"),
                modified_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                clinician_id = table.Column<Guid>(type: "uuid", nullable: false),
                clinician_document_id = table.Column<Guid>(type: "uuid", nullable: true),
                auto_generated = table.Column<bool>(type: "boolean", nullable: false),
                sort_order = table.Column<int>(type: "integer", nullable: false),
                text = table.Column<string>(type: "text", nullable: false, collation: "ci_collation"),
                institution = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true, collation: "ci_collation"),
                url = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true, collation: "ci_collation"),
                start_date = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                end_date = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                city = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true, collation: "ci_collation"),
                state_name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true, collation: "ci_collation"),
                country = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true, collation: "ci_collation"),
                postal_code = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true, collation: "ci_collation")
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_clinician_committee", x => x.id);
                table.ForeignKey(
                    name: "fk_clinician_committee_clinician_clinician_id",
                    column: x => x.clinician_id,
                    principalTable: "clinician",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "fk_clinician_committee_clinician_document_clinician_document_id",
                    column: x => x.clinician_document_id,
                    principalTable: "clinician_document",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "clinician_community_activity",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                created_by = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, collation: "ci_collation"),
                created_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                modified_by = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, collation: "ci_collation"),
                modified_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                clinician_id = table.Column<Guid>(type: "uuid", nullable: false),
                clinician_document_id = table.Column<Guid>(type: "uuid", nullable: true),
                auto_generated = table.Column<bool>(type: "boolean", nullable: false),
                sort_order = table.Column<int>(type: "integer", nullable: false),
                text = table.Column<string>(type: "text", nullable: false, collation: "ci_collation"),
                institution = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true, collation: "ci_collation"),
                url = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true, collation: "ci_collation"),
                start_date = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                end_date = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                city = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true, collation: "ci_collation"),
                state_name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true, collation: "ci_collation"),
                country = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true, collation: "ci_collation"),
                postal_code = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true, collation: "ci_collation")
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_clinician_community_activity", x => x.id);
                table.ForeignKey(
                    name: "fk_clinician_community_activity_clinician_clinician_id",
                    column: x => x.clinician_id,
                    principalTable: "clinician",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "fk_clinician_community_activity_clinician_document_clinician_d",
                    column: x => x.clinician_document_id,
                    principalTable: "clinician_document",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "clinician_education",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                clinician_id = table.Column<Guid>(type: "uuid", nullable: false),
                clinician_document_id = table.Column<Guid>(type: "uuid", nullable: true),
                auto_generated = table.Column<bool>(type: "boolean", nullable: false),
                sort_order = table.Column<int>(type: "integer", nullable: false),
                school_name = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true, collation: "ci_collation"),
                degree_type = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true, collation: "ci_collation"),
                degree_name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true, collation: "ci_collation"),
                major = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true, collation: "ci_collation"),
                city = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true, collation: "ci_collation"),
                state_name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true, collation: "ci_collation"),
                country = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true, collation: "ci_collation"),
                postal_code = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true, collation: "ci_collation"),
                start_date = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                end_date = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                text = table.Column<string>(type: "text", nullable: true, collation: "ci_collation"),
                created_by = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, collation: "ci_collation"),
                created_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                modified_by = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, collation: "ci_collation"),
                modified_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_clinician_education", x => x.id);
                table.ForeignKey(
                    name: "fk_clinician_education_clinician_clinician_id",
                    column: x => x.clinician_id,
                    principalTable: "clinician",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "fk_clinician_education_clinician_document_clinician_document_id",
                    column: x => x.clinician_document_id,
                    principalTable: "clinician_document",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "clinician_employment",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                clinician_id = table.Column<Guid>(type: "uuid", nullable: false),
                clinician_document_id = table.Column<Guid>(type: "uuid", nullable: true),
                auto_generated = table.Column<bool>(type: "boolean", nullable: false),
                sort_order = table.Column<int>(type: "integer", nullable: false),
                employer = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true, collation: "ci_collation"),
                title = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true, collation: "ci_collation"),
                position = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true, collation: "ci_collation"),
                division = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true, collation: "ci_collation"),
                city = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true, collation: "ci_collation"),
                state_name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true, collation: "ci_collation"),
                country = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true, collation: "ci_collation"),
                postal_code = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true, collation: "ci_collation"),
                start_date = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                end_date = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                description = table.Column<string>(type: "text", nullable: true, collation: "ci_collation"),
                text = table.Column<string>(type: "text", nullable: true, collation: "ci_collation"),
                created_by = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, collation: "ci_collation"),
                created_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                modified_by = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, collation: "ci_collation"),
                modified_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_clinician_employment", x => x.id);
                table.ForeignKey(
                    name: "fk_clinician_employment_clinician_clinician_id",
                    column: x => x.clinician_id,
                    principalTable: "clinician",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "fk_clinician_employment_clinician_document_clinician_document_",
                    column: x => x.clinician_document_id,
                    principalTable: "clinician_document",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "clinician_fellowship",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                created_by = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, collation: "ci_collation"),
                created_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                modified_by = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, collation: "ci_collation"),
                modified_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                clinician_id = table.Column<Guid>(type: "uuid", nullable: false),
                clinician_document_id = table.Column<Guid>(type: "uuid", nullable: true),
                auto_generated = table.Column<bool>(type: "boolean", nullable: false),
                sort_order = table.Column<int>(type: "integer", nullable: false),
                text = table.Column<string>(type: "text", nullable: false, collation: "ci_collation"),
                institution = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true, collation: "ci_collation"),
                url = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true, collation: "ci_collation"),
                start_date = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                end_date = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                city = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true, collation: "ci_collation"),
                state_name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true, collation: "ci_collation"),
                country = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true, collation: "ci_collation"),
                postal_code = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true, collation: "ci_collation")
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_clinician_fellowship", x => x.id);
                table.ForeignKey(
                    name: "fk_clinician_fellowship_clinician_clinician_id",
                    column: x => x.clinician_id,
                    principalTable: "clinician",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "fk_clinician_fellowship_clinician_document_clinician_document_",
                    column: x => x.clinician_document_id,
                    principalTable: "clinician_document",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "clinician_internship",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                created_by = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, collation: "ci_collation"),
                created_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                modified_by = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, collation: "ci_collation"),
                modified_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                clinician_id = table.Column<Guid>(type: "uuid", nullable: false),
                clinician_document_id = table.Column<Guid>(type: "uuid", nullable: true),
                auto_generated = table.Column<bool>(type: "boolean", nullable: false),
                sort_order = table.Column<int>(type: "integer", nullable: false),
                text = table.Column<string>(type: "text", nullable: false, collation: "ci_collation"),
                institution = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true, collation: "ci_collation"),
                url = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true, collation: "ci_collation"),
                start_date = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                end_date = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                city = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true, collation: "ci_collation"),
                state_name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true, collation: "ci_collation"),
                country = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true, collation: "ci_collation"),
                postal_code = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true, collation: "ci_collation")
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_clinician_internship", x => x.id);
                table.ForeignKey(
                    name: "fk_clinician_internship_clinician_clinician_id",
                    column: x => x.clinician_id,
                    principalTable: "clinician",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "fk_clinician_internship_clinician_document_clinician_document_",
                    column: x => x.clinician_document_id,
                    principalTable: "clinician_document",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "clinician_language",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                clinician_id = table.Column<Guid>(type: "uuid", nullable: false),
                clinician_document_id = table.Column<Guid>(type: "uuid", nullable: true),
                auto_generated = table.Column<bool>(type: "boolean", nullable: false),
                sort_order = table.Column<int>(type: "integer", nullable: false),
                text = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false, collation: "ci_collation"),
                created_by = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, collation: "ci_collation"),
                created_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                modified_by = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, collation: "ci_collation"),
                modified_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_clinician_language", x => x.id);
                table.ForeignKey(
                    name: "fk_clinician_language_clinician_clinician_id",
                    column: x => x.clinician_id,
                    principalTable: "clinician",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "fk_clinician_language_clinician_document_clinician_document_id",
                    column: x => x.clinician_document_id,
                    principalTable: "clinician_document",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "clinician_membership",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                created_by = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, collation: "ci_collation"),
                created_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                modified_by = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, collation: "ci_collation"),
                modified_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                clinician_id = table.Column<Guid>(type: "uuid", nullable: false),
                clinician_document_id = table.Column<Guid>(type: "uuid", nullable: true),
                auto_generated = table.Column<bool>(type: "boolean", nullable: false),
                sort_order = table.Column<int>(type: "integer", nullable: false),
                text = table.Column<string>(type: "text", nullable: false, collation: "ci_collation"),
                institution = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true, collation: "ci_collation"),
                url = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true, collation: "ci_collation"),
                start_date = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                end_date = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                city = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true, collation: "ci_collation"),
                state_name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true, collation: "ci_collation"),
                country = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true, collation: "ci_collation"),
                postal_code = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true, collation: "ci_collation")
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_clinician_membership", x => x.id);
                table.ForeignKey(
                    name: "fk_clinician_membership_clinician_clinician_id",
                    column: x => x.clinician_id,
                    principalTable: "clinician",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "fk_clinician_membership_clinician_document_clinician_document_",
                    column: x => x.clinician_document_id,
                    principalTable: "clinician_document",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "clinician_presentation",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                created_by = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, collation: "ci_collation"),
                created_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                modified_by = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, collation: "ci_collation"),
                modified_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                clinician_id = table.Column<Guid>(type: "uuid", nullable: false),
                clinician_document_id = table.Column<Guid>(type: "uuid", nullable: true),
                auto_generated = table.Column<bool>(type: "boolean", nullable: false),
                sort_order = table.Column<int>(type: "integer", nullable: false),
                text = table.Column<string>(type: "text", nullable: false, collation: "ci_collation"),
                institution = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true, collation: "ci_collation"),
                url = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true, collation: "ci_collation"),
                start_date = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                end_date = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                city = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true, collation: "ci_collation"),
                state_name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true, collation: "ci_collation"),
                country = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true, collation: "ci_collation"),
                postal_code = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true, collation: "ci_collation")
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_clinician_presentation", x => x.id);
                table.ForeignKey(
                    name: "fk_clinician_presentation_clinician_clinician_id",
                    column: x => x.clinician_id,
                    principalTable: "clinician",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "fk_clinician_presentation_clinician_document_clinician_documen",
                    column: x => x.clinician_document_id,
                    principalTable: "clinician_document",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "clinician_publication",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                created_by = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, collation: "ci_collation"),
                created_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                modified_by = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, collation: "ci_collation"),
                modified_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                clinician_id = table.Column<Guid>(type: "uuid", nullable: false),
                clinician_document_id = table.Column<Guid>(type: "uuid", nullable: true),
                auto_generated = table.Column<bool>(type: "boolean", nullable: false),
                sort_order = table.Column<int>(type: "integer", nullable: false),
                text = table.Column<string>(type: "text", nullable: false, collation: "ci_collation"),
                institution = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true, collation: "ci_collation"),
                url = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true, collation: "ci_collation"),
                start_date = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                end_date = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                city = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true, collation: "ci_collation"),
                state_name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true, collation: "ci_collation"),
                country = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true, collation: "ci_collation"),
                postal_code = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true, collation: "ci_collation")
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_clinician_publication", x => x.id);
                table.ForeignKey(
                    name: "fk_clinician_publication_clinician_clinician_id",
                    column: x => x.clinician_id,
                    principalTable: "clinician",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "fk_clinician_publication_clinician_document_clinician_document",
                    column: x => x.clinician_document_id,
                    principalTable: "clinician_document",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "clinician_reference",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                clinician_id = table.Column<Guid>(type: "uuid", nullable: false),
                clinician_document_id = table.Column<Guid>(type: "uuid", nullable: true),
                auto_generated = table.Column<bool>(type: "boolean", nullable: false),
                sort_order = table.Column<int>(type: "integer", nullable: false),
                formatted_name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true, collation: "ci_collation"),
                position = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true, collation: "ci_collation"),
                relationship = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: true, collation: "ci_collation"),
                organization = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true, collation: "ci_collation"),
                email = table.Column<string>(type: "character varying(254)", maxLength: 254, nullable: true, collation: "ci_collation"),
                phone = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, collation: "ci_collation"),
                location = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true, collation: "ci_collation"),
                text = table.Column<string>(type: "text", nullable: true, collation: "ci_collation"),
                status = table.Column<int>(type: "integer", nullable: false),
                requested_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                responded_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                created_by = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, collation: "ci_collation"),
                created_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                modified_by = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, collation: "ci_collation"),
                modified_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_clinician_reference", x => x.id);
                table.ForeignKey(
                    name: "fk_clinician_reference_clinician_clinician_id",
                    column: x => x.clinician_id,
                    principalTable: "clinician",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "fk_clinician_reference_clinician_document_clinician_document_id",
                    column: x => x.clinician_document_id,
                    principalTable: "clinician_document",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "clinician_research",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                created_by = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, collation: "ci_collation"),
                created_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                modified_by = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, collation: "ci_collation"),
                modified_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                clinician_id = table.Column<Guid>(type: "uuid", nullable: false),
                clinician_document_id = table.Column<Guid>(type: "uuid", nullable: true),
                auto_generated = table.Column<bool>(type: "boolean", nullable: false),
                sort_order = table.Column<int>(type: "integer", nullable: false),
                text = table.Column<string>(type: "text", nullable: false, collation: "ci_collation"),
                institution = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true, collation: "ci_collation"),
                url = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true, collation: "ci_collation"),
                start_date = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                end_date = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                city = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true, collation: "ci_collation"),
                state_name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true, collation: "ci_collation"),
                country = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true, collation: "ci_collation"),
                postal_code = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true, collation: "ci_collation")
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_clinician_research", x => x.id);
                table.ForeignKey(
                    name: "fk_clinician_research_clinician_clinician_id",
                    column: x => x.clinician_id,
                    principalTable: "clinician",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "fk_clinician_research_clinician_document_clinician_document_id",
                    column: x => x.clinician_document_id,
                    principalTable: "clinician_document",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "clinician_residency",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                created_by = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, collation: "ci_collation"),
                created_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                modified_by = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, collation: "ci_collation"),
                modified_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                clinician_id = table.Column<Guid>(type: "uuid", nullable: false),
                clinician_document_id = table.Column<Guid>(type: "uuid", nullable: true),
                auto_generated = table.Column<bool>(type: "boolean", nullable: false),
                sort_order = table.Column<int>(type: "integer", nullable: false),
                text = table.Column<string>(type: "text", nullable: false, collation: "ci_collation"),
                institution = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true, collation: "ci_collation"),
                url = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true, collation: "ci_collation"),
                start_date = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                end_date = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                city = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true, collation: "ci_collation"),
                state_name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true, collation: "ci_collation"),
                country = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true, collation: "ci_collation"),
                postal_code = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true, collation: "ci_collation")
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_clinician_residency", x => x.id);
                table.ForeignKey(
                    name: "fk_clinician_residency_clinician_clinician_id",
                    column: x => x.clinician_id,
                    principalTable: "clinician",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "fk_clinician_residency_clinician_document_clinician_document_id",
                    column: x => x.clinician_document_id,
                    principalTable: "clinician_document",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "clinician_skill",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                clinician_id = table.Column<Guid>(type: "uuid", nullable: false),
                clinician_document_id = table.Column<Guid>(type: "uuid", nullable: true),
                auto_generated = table.Column<bool>(type: "boolean", nullable: false),
                sort_order = table.Column<int>(type: "integer", nullable: false),
                text = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false, collation: "ci_collation"),
                months = table.Column<int>(type: "integer", nullable: false),
                created_by = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, collation: "ci_collation"),
                created_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                modified_by = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, collation: "ci_collation"),
                modified_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_clinician_skill", x => x.id);
                table.ForeignKey(
                    name: "fk_clinician_skill_clinician_clinician_id",
                    column: x => x.clinician_id,
                    principalTable: "clinician",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "fk_clinician_skill_clinician_document_clinician_document_id",
                    column: x => x.clinician_document_id,
                    principalTable: "clinician_document",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "clinician_state_license",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                clinician_id = table.Column<Guid>(type: "uuid", nullable: false),
                clinician_document_id = table.Column<Guid>(type: "uuid", nullable: true),
                auto_generated = table.Column<bool>(type: "boolean", nullable: false),
                sort_order = table.Column<int>(type: "integer", nullable: false),
                state_name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false, collation: "ci_collation"),
                state_id = table.Column<Guid>(type: "uuid", nullable: true),
                discipline_id = table.Column<Guid>(type: "uuid", nullable: true),
                license_number = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, collation: "ci_collation"),
                start_date = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                expire_date = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                is_active = table.Column<bool>(type: "boolean", nullable: false),
                is_training = table.Column<bool>(type: "boolean", nullable: false),
                is_compact = table.Column<bool>(type: "boolean", nullable: false),
                status = table.Column<int>(type: "integer", nullable: false),
                verified_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                created_by = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, collation: "ci_collation"),
                created_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                modified_by = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, collation: "ci_collation"),
                modified_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_clinician_state_license", x => x.id);
                table.ForeignKey(
                    name: "fk_clinician_state_license_clinician_clinician_id",
                    column: x => x.clinician_id,
                    principalTable: "clinician",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "fk_clinician_state_license_clinician_document_clinician_docume",
                    column: x => x.clinician_document_id,
                    principalTable: "clinician_document",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "fk_clinician_state_license_discipline_discipline_id",
                    column: x => x.discipline_id,
                    principalTable: "discipline",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "fk_clinician_state_license_state_state_id",
                    column: x => x.state_id,
                    principalTable: "state",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "clinician_volunteer",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                created_by = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, collation: "ci_collation"),
                created_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                modified_by = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, collation: "ci_collation"),
                modified_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                clinician_id = table.Column<Guid>(type: "uuid", nullable: false),
                clinician_document_id = table.Column<Guid>(type: "uuid", nullable: true),
                auto_generated = table.Column<bool>(type: "boolean", nullable: false),
                sort_order = table.Column<int>(type: "integer", nullable: false),
                text = table.Column<string>(type: "text", nullable: false, collation: "ci_collation"),
                institution = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true, collation: "ci_collation"),
                url = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true, collation: "ci_collation"),
                start_date = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                end_date = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                city = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true, collation: "ci_collation"),
                state_name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true, collation: "ci_collation"),
                country = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true, collation: "ci_collation"),
                postal_code = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true, collation: "ci_collation")
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_clinician_volunteer", x => x.id);
                table.ForeignKey(
                    name: "fk_clinician_volunteer_clinician_clinician_id",
                    column: x => x.clinician_id,
                    principalTable: "clinician",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "fk_clinician_volunteer_clinician_document_clinician_document_id",
                    column: x => x.clinician_document_id,
                    principalTable: "clinician_document",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "device_token",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                clinician_id = table.Column<Guid>(type: "uuid", nullable: true),
                facility_user_id = table.Column<Guid>(type: "uuid", nullable: true),
                token = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false, collation: "ci_collation"),
                platform = table.Column<int>(type: "integer", nullable: false),
                device_name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true, collation: "ci_collation"),
                last_seen_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                is_active = table.Column<bool>(type: "boolean", nullable: false),
                created_by = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, collation: "ci_collation"),
                created_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                modified_by = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, collation: "ci_collation"),
                modified_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_device_token", x => x.id);
                table.ForeignKey(
                    name: "fk_device_token_clinician_clinician_id",
                    column: x => x.clinician_id,
                    principalTable: "clinician",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "fk_device_token_facility_user_facility_user_id",
                    column: x => x.facility_user_id,
                    principalTable: "facility_user",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "job",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                reference_id = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false, collation: "ci_collation"),
                title = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false, collation: "ci_collation"),
                summary = table.Column<string>(type: "character varying(400)", maxLength: 400, nullable: true, collation: "ci_collation"),
                discipline_id = table.Column<Guid>(type: "uuid", nullable: false),
                specialty_id = table.Column<Guid>(type: "uuid", nullable: false),
                job_type_id = table.Column<Guid>(type: "uuid", nullable: false),
                state_id = table.Column<Guid>(type: "uuid", nullable: false),
                city = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true, collation: "ci_collation"),
                zip = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: true, collation: "ci_collation"),
                latitude = table.Column<double>(type: "numeric(18,4)", nullable: true),
                longitude = table.Column<double>(type: "numeric(18,4)", nullable: true),
                facility_id = table.Column<Guid>(type: "uuid", nullable: false),
                setting = table.Column<string>(type: "character varying(250)", maxLength: 250, nullable: true, collation: "ci_collation"),
                start_date = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                end_date = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                duration_weeks = table.Column<int>(type: "integer", nullable: false),
                hours_per_week = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: true, collation: "ci_collation"),
                shift = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true, collation: "ci_collation"),
                call = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true, collation: "ci_collation"),
                comp_unit = table.Column<int>(type: "integer", nullable: false),
                comp_value = table.Column<decimal>(type: "numeric(18,4)", nullable: false),
                comp_value_max = table.Column<decimal>(type: "numeric(18,4)", nullable: true),
                is_telehealth = table.Column<bool>(type: "boolean", nullable: false),
                is_board_certification_required = table.Column<bool>(type: "boolean", nullable: false),
                requirements = table.Column<string>(type: "jsonb", nullable: true),
                description = table.Column<string>(type: "jsonb", nullable: true),
                highlights = table.Column<string>(type: "jsonb", nullable: true),
                posted_date = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                is_featured = table.Column<bool>(type: "boolean", nullable: false),
                is_hot = table.Column<bool>(type: "boolean", nullable: false),
                open_positions = table.Column<int>(type: "integer", nullable: false),
                status = table.Column<int>(type: "integer", nullable: false),
                filled_date = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                view_count = table.Column<int>(type: "integer", nullable: false),
                created_by_facility_user_id = table.Column<Guid>(type: "uuid", nullable: true),
                is_active = table.Column<bool>(type: "boolean", nullable: false),
                is_deleted = table.Column<bool>(type: "boolean", nullable: false),
                created_by = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, collation: "ci_collation"),
                created_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                modified_by = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, collation: "ci_collation"),
                modified_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_job", x => x.id);
                table.ForeignKey(
                    name: "fk_job_discipline_discipline_id",
                    column: x => x.discipline_id,
                    principalTable: "discipline",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "fk_job_facility_facility_id",
                    column: x => x.facility_id,
                    principalTable: "facility",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "fk_job_facility_user_created_by_facility_user_id",
                    column: x => x.created_by_facility_user_id,
                    principalTable: "facility_user",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "fk_job_job_type_job_type_id",
                    column: x => x.job_type_id,
                    principalTable: "job_type",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "fk_job_specialty_specialty_id",
                    column: x => x.specialty_id,
                    principalTable: "specialty",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "fk_job_state_state_id",
                    column: x => x.state_id,
                    principalTable: "state",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "job_template",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                facility_id = table.Column<Guid>(type: "uuid", nullable: false),
                name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false, collation: "ci_collation"),
                title = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false, collation: "ci_collation"),
                summary = table.Column<string>(type: "character varying(400)", maxLength: 400, nullable: true, collation: "ci_collation"),
                discipline_id = table.Column<Guid>(type: "uuid", nullable: false),
                specialty_id = table.Column<Guid>(type: "uuid", nullable: false),
                job_type_id = table.Column<Guid>(type: "uuid", nullable: false),
                state_id = table.Column<Guid>(type: "uuid", nullable: true),
                city = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true, collation: "ci_collation"),
                zip = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: true, collation: "ci_collation"),
                setting = table.Column<string>(type: "character varying(250)", maxLength: 250, nullable: true, collation: "ci_collation"),
                duration_weeks = table.Column<int>(type: "integer", nullable: true),
                hours_per_week = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: true, collation: "ci_collation"),
                shift = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true, collation: "ci_collation"),
                call = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true, collation: "ci_collation"),
                comp_unit = table.Column<int>(type: "integer", nullable: false),
                comp_value = table.Column<decimal>(type: "numeric(18,4)", nullable: true),
                comp_value_max = table.Column<decimal>(type: "numeric(18,4)", nullable: true),
                is_telehealth = table.Column<bool>(type: "boolean", nullable: false),
                is_board_certification_required = table.Column<bool>(type: "boolean", nullable: false),
                requirements = table.Column<string>(type: "jsonb", nullable: true),
                description = table.Column<string>(type: "jsonb", nullable: true),
                highlights = table.Column<string>(type: "jsonb", nullable: true),
                created_by_facility_user_id = table.Column<Guid>(type: "uuid", nullable: true),
                use_count = table.Column<int>(type: "integer", nullable: false),
                last_used_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                is_deleted = table.Column<bool>(type: "boolean", nullable: false),
                created_by = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, collation: "ci_collation"),
                created_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                modified_by = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, collation: "ci_collation"),
                modified_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_job_template", x => x.id);
                table.ForeignKey(
                    name: "fk_job_template_discipline_discipline_id",
                    column: x => x.discipline_id,
                    principalTable: "discipline",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "fk_job_template_facility_facility_id",
                    column: x => x.facility_id,
                    principalTable: "facility",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "fk_job_template_facility_user_created_by_facility_user_id",
                    column: x => x.created_by_facility_user_id,
                    principalTable: "facility_user",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "fk_job_template_job_type_job_type_id",
                    column: x => x.job_type_id,
                    principalTable: "job_type",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "fk_job_template_specialty_specialty_id",
                    column: x => x.specialty_id,
                    principalTable: "specialty",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "fk_job_template_state_state_id",
                    column: x => x.state_id,
                    principalTable: "state",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "party",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                clinician_id = table.Column<Guid>(type: "uuid", nullable: true),
                facility_user_id = table.Column<Guid>(type: "uuid", nullable: true),
                created_by = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, collation: "ci_collation"),
                created_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                modified_by = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, collation: "ci_collation"),
                modified_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_party", x => x.id);
                table.ForeignKey(
                    name: "fk_party_clinician_clinician_id",
                    column: x => x.clinician_id,
                    principalTable: "clinician",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "fk_party_facility_user_facility_user_id",
                    column: x => x.facility_user_id,
                    principalTable: "facility_user",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "password_reset_token",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                clinician_id = table.Column<Guid>(type: "uuid", nullable: true),
                facility_user_id = table.Column<Guid>(type: "uuid", nullable: true),
                token_hash = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false, collation: "ci_collation"),
                expires_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                consumed_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                is_invitation = table.Column<bool>(type: "boolean", nullable: false),
                created_by = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, collation: "ci_collation"),
                created_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                modified_by = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, collation: "ci_collation"),
                modified_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_password_reset_token", x => x.id);
                table.ForeignKey(
                    name: "fk_password_reset_token_clinician_clinician_id",
                    column: x => x.clinician_id,
                    principalTable: "clinician",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "fk_password_reset_token_facility_user_facility_user_id",
                    column: x => x.facility_user_id,
                    principalTable: "facility_user",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "conversation",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                subject = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true, collation: "ci_collation"),
                job_id = table.Column<Guid>(type: "uuid", nullable: true),
                last_message_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                last_message_preview = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true, collation: "ci_collation"),
                created_by = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, collation: "ci_collation"),
                created_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                modified_by = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, collation: "ci_collation"),
                modified_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_conversation", x => x.id);
                table.ForeignKey(
                    name: "fk_conversation_job_job_id",
                    column: x => x.job_id,
                    principalTable: "job",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "job_application",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                clinician_id = table.Column<Guid>(type: "uuid", nullable: false),
                job_id = table.Column<Guid>(type: "uuid", nullable: false),
                text = table.Column<string>(type: "text", nullable: false, collation: "ci_collation"),
                status = table.Column<int>(type: "integer", nullable: false),
                source = table.Column<int>(type: "integer", nullable: false),
                status_changed_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                viewed_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                is_withdrawn = table.Column<bool>(type: "boolean", nullable: false),
                withdrawn_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                is_archived = table.Column<bool>(type: "boolean", nullable: false),
                archived_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                facility_note = table.Column<string>(type: "character varying(4000)", maxLength: 4000, nullable: true, collation: "ci_collation"),
                created_by = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, collation: "ci_collation"),
                created_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                modified_by = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, collation: "ci_collation"),
                modified_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_job_application", x => x.id);
                table.ForeignKey(
                    name: "fk_job_application_clinician_clinician_id",
                    column: x => x.clinician_id,
                    principalTable: "clinician",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "fk_job_application_job_job_id",
                    column: x => x.job_id,
                    principalTable: "job",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "saved_job",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                clinician_id = table.Column<Guid>(type: "uuid", nullable: false),
                job_id = table.Column<Guid>(type: "uuid", nullable: false),
                created_by = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, collation: "ci_collation"),
                created_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                modified_by = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, collation: "ci_collation"),
                modified_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_saved_job", x => x.id);
                table.ForeignKey(
                    name: "fk_saved_job_clinician_clinician_id",
                    column: x => x.clinician_id,
                    principalTable: "clinician",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "fk_saved_job_job_job_id",
                    column: x => x.job_id,
                    principalTable: "job",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "conversation_participant",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                conversation_id = table.Column<Guid>(type: "uuid", nullable: false),
                party_id = table.Column<Guid>(type: "uuid", nullable: false),
                last_read_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                is_archived = table.Column<bool>(type: "boolean", nullable: false),
                created_by = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, collation: "ci_collation"),
                created_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                modified_by = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, collation: "ci_collation"),
                modified_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_conversation_participant", x => x.id);
                table.ForeignKey(
                    name: "fk_conversation_participant_conversation_conversation_id",
                    column: x => x.conversation_id,
                    principalTable: "conversation",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "fk_conversation_participant_party_party_id",
                    column: x => x.party_id,
                    principalTable: "party",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "message",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                conversation_id = table.Column<Guid>(type: "uuid", nullable: false),
                sender_party_id = table.Column<Guid>(type: "uuid", nullable: false),
                body = table.Column<string>(type: "text", nullable: false, collation: "ci_collation"),
                sent_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                is_deleted = table.Column<bool>(type: "boolean", nullable: false),
                created_by = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, collation: "ci_collation"),
                created_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                modified_by = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, collation: "ci_collation"),
                modified_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_message", x => x.id);
                table.ForeignKey(
                    name: "fk_message_conversation_conversation_id",
                    column: x => x.conversation_id,
                    principalTable: "conversation",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "fk_message_party_sender_party_id",
                    column: x => x.sender_party_id,
                    principalTable: "party",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "interview",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                job_application_id = table.Column<Guid>(type: "uuid", nullable: false),
                round = table.Column<int>(type: "integer", nullable: false),
                mode = table.Column<int>(type: "integer", nullable: false),
                status = table.Column<int>(type: "integer", nullable: false),
                scheduled_start = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                duration_minutes = table.Column<int>(type: "integer", nullable: true),
                location = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true, collation: "ci_collation"),
                meeting_url = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true, collation: "ci_collation"),
                facility_note = table.Column<string>(type: "character varying(4000)", maxLength: 4000, nullable: true, collation: "ci_collation"),
                clinician_note = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true, collation: "ci_collation"),
                created_by_facility_user_id = table.Column<Guid>(type: "uuid", nullable: true),
                status_changed_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                created_by = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, collation: "ci_collation"),
                created_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                modified_by = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, collation: "ci_collation"),
                modified_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_interview", x => x.id);
                table.ForeignKey(
                    name: "fk_interview_facility_user_created_by_facility_user_id",
                    column: x => x.created_by_facility_user_id,
                    principalTable: "facility_user",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "fk_interview_job_application_job_application_id",
                    column: x => x.job_application_id,
                    principalTable: "job_application",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "offer",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                job_application_id = table.Column<Guid>(type: "uuid", nullable: false),
                status = table.Column<int>(type: "integer", nullable: false),
                comp_value = table.Column<decimal>(type: "numeric(18,4)", nullable: false),
                comp_unit = table.Column<int>(type: "integer", nullable: false),
                start_date = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                duration_weeks = table.Column<int>(type: "integer", nullable: true),
                hours_per_week = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: true, collation: "ci_collation"),
                expires_on = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                terms = table.Column<string>(type: "character varying(4000)", maxLength: 4000, nullable: true, collation: "ci_collation"),
                clinician_response_note = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true, collation: "ci_collation"),
                extended_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                responded_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                created_by_facility_user_id = table.Column<Guid>(type: "uuid", nullable: true),
                status_changed_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                created_by = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, collation: "ci_collation"),
                created_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                modified_by = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, collation: "ci_collation"),
                modified_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_offer", x => x.id);
                table.ForeignKey(
                    name: "fk_offer_facility_user_created_by_facility_user_id",
                    column: x => x.created_by_facility_user_id,
                    principalTable: "facility_user",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "fk_offer_job_application_job_application_id",
                    column: x => x.job_application_id,
                    principalTable: "job_application",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "interview_slot",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                interview_id = table.Column<Guid>(type: "uuid", nullable: false),
                proposed_start = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                duration_minutes = table.Column<int>(type: "integer", nullable: false),
                is_selected = table.Column<bool>(type: "boolean", nullable: false),
                created_by = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, collation: "ci_collation"),
                created_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                modified_by = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, collation: "ci_collation"),
                modified_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_interview_slot", x => x.id);
                table.ForeignKey(
                    name: "fk_interview_slot_interview_interview_id",
                    column: x => x.interview_id,
                    principalTable: "interview",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateIndex(
            name: "ix_clinician_discipline_id",
            table: "clinician",
            column: "discipline_id");

        migrationBuilder.CreateIndex(
            name: "ix_clinician_email",
            table: "clinician",
            column: "email",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_Clinician_Id",
            table: "clinician",
            column: "id");

        migrationBuilder.CreateIndex(
            name: "ix_clinician_is_board_certified",
            table: "clinician",
            column: "is_board_certified");

        migrationBuilder.CreateIndex(
            name: "ix_clinician_slug",
            table: "clinician",
            column: "slug");

        migrationBuilder.CreateIndex(
            name: "ix_clinician_specialty_id",
            table: "clinician",
            column: "specialty_id");

        migrationBuilder.CreateIndex(
            name: "ix_clinician_state_id",
            table: "clinician",
            column: "state_id");

        migrationBuilder.CreateIndex(
            name: "ix_clinician_achievement_clinician_document_id",
            table: "clinician_achievement",
            column: "clinician_document_id");

        migrationBuilder.CreateIndex(
            name: "ix_clinician_achievement_clinician_id",
            table: "clinician_achievement",
            column: "clinician_id");

        migrationBuilder.CreateIndex(
            name: "ix_clinician_achievement_clinician_id_sort_order",
            table: "clinician_achievement",
            columns: new[] { "clinician_id", "sort_order" });

        migrationBuilder.CreateIndex(
            name: "IX_ClinicianAchievement_Id",
            table: "clinician_achievement",
            column: "id");

        migrationBuilder.CreateIndex(
            name: "ix_clinician_award_clinician_document_id",
            table: "clinician_award",
            column: "clinician_document_id");

        migrationBuilder.CreateIndex(
            name: "ix_clinician_award_clinician_id",
            table: "clinician_award",
            column: "clinician_id");

        migrationBuilder.CreateIndex(
            name: "ix_clinician_award_clinician_id_sort_order",
            table: "clinician_award",
            columns: new[] { "clinician_id", "sort_order" });

        migrationBuilder.CreateIndex(
            name: "IX_ClinicianAward_Id",
            table: "clinician_award",
            column: "id");

        migrationBuilder.CreateIndex(
            name: "ix_clinician_certification_clinician_document_id",
            table: "clinician_certification",
            column: "clinician_document_id");

        migrationBuilder.CreateIndex(
            name: "ix_clinician_certification_clinician_id",
            table: "clinician_certification",
            column: "clinician_id");

        migrationBuilder.CreateIndex(
            name: "ix_clinician_certification_clinician_id_sort_order",
            table: "clinician_certification",
            columns: new[] { "clinician_id", "sort_order" });

        migrationBuilder.CreateIndex(
            name: "IX_ClinicianCertification_Id",
            table: "clinician_certification",
            column: "id");

        migrationBuilder.CreateIndex(
            name: "ix_clinician_committee_clinician_document_id",
            table: "clinician_committee",
            column: "clinician_document_id");

        migrationBuilder.CreateIndex(
            name: "ix_clinician_committee_clinician_id",
            table: "clinician_committee",
            column: "clinician_id");

        migrationBuilder.CreateIndex(
            name: "ix_clinician_committee_clinician_id_sort_order",
            table: "clinician_committee",
            columns: new[] { "clinician_id", "sort_order" });

        migrationBuilder.CreateIndex(
            name: "IX_ClinicianCommittee_Id",
            table: "clinician_committee",
            column: "id");

        migrationBuilder.CreateIndex(
            name: "ix_clinician_community_activity_clinician_document_id",
            table: "clinician_community_activity",
            column: "clinician_document_id");

        migrationBuilder.CreateIndex(
            name: "ix_clinician_community_activity_clinician_id",
            table: "clinician_community_activity",
            column: "clinician_id");

        migrationBuilder.CreateIndex(
            name: "ix_clinician_community_activity_clinician_id_sort_order",
            table: "clinician_community_activity",
            columns: new[] { "clinician_id", "sort_order" });

        migrationBuilder.CreateIndex(
            name: "IX_ClinicianCommunityActivity_Id",
            table: "clinician_community_activity",
            column: "id");

        migrationBuilder.CreateIndex(
            name: "ix_clinician_document_clinician_id",
            table: "clinician_document",
            column: "clinician_id");

        migrationBuilder.CreateIndex(
            name: "ix_clinician_document_clinician_id_document_type_is_current",
            table: "clinician_document",
            columns: new[] { "clinician_id", "document_type", "is_current" });

        migrationBuilder.CreateIndex(
            name: "ix_clinician_document_content_hash",
            table: "clinician_document",
            column: "content_hash");

        migrationBuilder.CreateIndex(
            name: "ix_clinician_document_document_type",
            table: "clinician_document",
            column: "document_type");

        migrationBuilder.CreateIndex(
            name: "ix_clinician_document_is_current",
            table: "clinician_document",
            column: "is_current");

        migrationBuilder.CreateIndex(
            name: "IX_ClinicianDocument_Id",
            table: "clinician_document",
            column: "id");

        migrationBuilder.CreateIndex(
            name: "ix_clinician_education_clinician_document_id",
            table: "clinician_education",
            column: "clinician_document_id");

        migrationBuilder.CreateIndex(
            name: "ix_clinician_education_clinician_id",
            table: "clinician_education",
            column: "clinician_id");

        migrationBuilder.CreateIndex(
            name: "ix_clinician_education_clinician_id_sort_order",
            table: "clinician_education",
            columns: new[] { "clinician_id", "sort_order" });

        migrationBuilder.CreateIndex(
            name: "IX_ClinicianEducation_Id",
            table: "clinician_education",
            column: "id");

        migrationBuilder.CreateIndex(
            name: "ix_clinician_employment_clinician_document_id",
            table: "clinician_employment",
            column: "clinician_document_id");

        migrationBuilder.CreateIndex(
            name: "ix_clinician_employment_clinician_id",
            table: "clinician_employment",
            column: "clinician_id");

        migrationBuilder.CreateIndex(
            name: "ix_clinician_employment_clinician_id_sort_order",
            table: "clinician_employment",
            columns: new[] { "clinician_id", "sort_order" });

        migrationBuilder.CreateIndex(
            name: "IX_ClinicianEmployment_Id",
            table: "clinician_employment",
            column: "id");

        migrationBuilder.CreateIndex(
            name: "ix_clinician_fellowship_clinician_document_id",
            table: "clinician_fellowship",
            column: "clinician_document_id");

        migrationBuilder.CreateIndex(
            name: "ix_clinician_fellowship_clinician_id",
            table: "clinician_fellowship",
            column: "clinician_id");

        migrationBuilder.CreateIndex(
            name: "ix_clinician_fellowship_clinician_id_sort_order",
            table: "clinician_fellowship",
            columns: new[] { "clinician_id", "sort_order" });

        migrationBuilder.CreateIndex(
            name: "IX_ClinicianFellowship_Id",
            table: "clinician_fellowship",
            column: "id");

        migrationBuilder.CreateIndex(
            name: "ix_clinician_internship_clinician_document_id",
            table: "clinician_internship",
            column: "clinician_document_id");

        migrationBuilder.CreateIndex(
            name: "ix_clinician_internship_clinician_id",
            table: "clinician_internship",
            column: "clinician_id");

        migrationBuilder.CreateIndex(
            name: "ix_clinician_internship_clinician_id_sort_order",
            table: "clinician_internship",
            columns: new[] { "clinician_id", "sort_order" });

        migrationBuilder.CreateIndex(
            name: "IX_ClinicianInternship_Id",
            table: "clinician_internship",
            column: "id");

        migrationBuilder.CreateIndex(
            name: "ix_clinician_language_clinician_document_id",
            table: "clinician_language",
            column: "clinician_document_id");

        migrationBuilder.CreateIndex(
            name: "ix_clinician_language_clinician_id",
            table: "clinician_language",
            column: "clinician_id");

        migrationBuilder.CreateIndex(
            name: "ix_clinician_language_clinician_id_sort_order",
            table: "clinician_language",
            columns: new[] { "clinician_id", "sort_order" });

        migrationBuilder.CreateIndex(
            name: "ix_clinician_language_text",
            table: "clinician_language",
            column: "text");

        migrationBuilder.CreateIndex(
            name: "IX_ClinicianLanguage_Id",
            table: "clinician_language",
            column: "id");

        migrationBuilder.CreateIndex(
            name: "ix_clinician_membership_clinician_document_id",
            table: "clinician_membership",
            column: "clinician_document_id");

        migrationBuilder.CreateIndex(
            name: "ix_clinician_membership_clinician_id",
            table: "clinician_membership",
            column: "clinician_id");

        migrationBuilder.CreateIndex(
            name: "ix_clinician_membership_clinician_id_sort_order",
            table: "clinician_membership",
            columns: new[] { "clinician_id", "sort_order" });

        migrationBuilder.CreateIndex(
            name: "IX_ClinicianMembership_Id",
            table: "clinician_membership",
            column: "id");

        migrationBuilder.CreateIndex(
            name: "ix_clinician_presentation_clinician_document_id",
            table: "clinician_presentation",
            column: "clinician_document_id");

        migrationBuilder.CreateIndex(
            name: "ix_clinician_presentation_clinician_id",
            table: "clinician_presentation",
            column: "clinician_id");

        migrationBuilder.CreateIndex(
            name: "ix_clinician_presentation_clinician_id_sort_order",
            table: "clinician_presentation",
            columns: new[] { "clinician_id", "sort_order" });

        migrationBuilder.CreateIndex(
            name: "IX_ClinicianPresentation_Id",
            table: "clinician_presentation",
            column: "id");

        migrationBuilder.CreateIndex(
            name: "ix_clinician_publication_clinician_document_id",
            table: "clinician_publication",
            column: "clinician_document_id");

        migrationBuilder.CreateIndex(
            name: "ix_clinician_publication_clinician_id",
            table: "clinician_publication",
            column: "clinician_id");

        migrationBuilder.CreateIndex(
            name: "ix_clinician_publication_clinician_id_sort_order",
            table: "clinician_publication",
            columns: new[] { "clinician_id", "sort_order" });

        migrationBuilder.CreateIndex(
            name: "IX_ClinicianPublication_Id",
            table: "clinician_publication",
            column: "id");

        migrationBuilder.CreateIndex(
            name: "ix_clinician_reference_clinician_document_id",
            table: "clinician_reference",
            column: "clinician_document_id");

        migrationBuilder.CreateIndex(
            name: "ix_clinician_reference_clinician_id",
            table: "clinician_reference",
            column: "clinician_id");

        migrationBuilder.CreateIndex(
            name: "ix_clinician_reference_clinician_id_sort_order",
            table: "clinician_reference",
            columns: new[] { "clinician_id", "sort_order" });

        migrationBuilder.CreateIndex(
            name: "ix_clinician_reference_status",
            table: "clinician_reference",
            column: "status");

        migrationBuilder.CreateIndex(
            name: "IX_ClinicianReference_Id",
            table: "clinician_reference",
            column: "id");

        migrationBuilder.CreateIndex(
            name: "ix_clinician_research_clinician_document_id",
            table: "clinician_research",
            column: "clinician_document_id");

        migrationBuilder.CreateIndex(
            name: "ix_clinician_research_clinician_id",
            table: "clinician_research",
            column: "clinician_id");

        migrationBuilder.CreateIndex(
            name: "ix_clinician_research_clinician_id_sort_order",
            table: "clinician_research",
            columns: new[] { "clinician_id", "sort_order" });

        migrationBuilder.CreateIndex(
            name: "IX_ClinicianResearch_Id",
            table: "clinician_research",
            column: "id");

        migrationBuilder.CreateIndex(
            name: "ix_clinician_residency_clinician_document_id",
            table: "clinician_residency",
            column: "clinician_document_id");

        migrationBuilder.CreateIndex(
            name: "ix_clinician_residency_clinician_id",
            table: "clinician_residency",
            column: "clinician_id");

        migrationBuilder.CreateIndex(
            name: "ix_clinician_residency_clinician_id_sort_order",
            table: "clinician_residency",
            columns: new[] { "clinician_id", "sort_order" });

        migrationBuilder.CreateIndex(
            name: "IX_ClinicianResidency_Id",
            table: "clinician_residency",
            column: "id");

        migrationBuilder.CreateIndex(
            name: "ix_clinician_skill_clinician_document_id",
            table: "clinician_skill",
            column: "clinician_document_id");

        migrationBuilder.CreateIndex(
            name: "ix_clinician_skill_clinician_id",
            table: "clinician_skill",
            column: "clinician_id");

        migrationBuilder.CreateIndex(
            name: "ix_clinician_skill_clinician_id_sort_order",
            table: "clinician_skill",
            columns: new[] { "clinician_id", "sort_order" });

        migrationBuilder.CreateIndex(
            name: "ix_clinician_skill_text",
            table: "clinician_skill",
            column: "text");

        migrationBuilder.CreateIndex(
            name: "IX_ClinicianSkill_Id",
            table: "clinician_skill",
            column: "id");

        migrationBuilder.CreateIndex(
            name: "ix_clinician_state_license_clinician_document_id",
            table: "clinician_state_license",
            column: "clinician_document_id");

        migrationBuilder.CreateIndex(
            name: "ix_clinician_state_license_clinician_id",
            table: "clinician_state_license",
            column: "clinician_id");

        migrationBuilder.CreateIndex(
            name: "ix_clinician_state_license_clinician_id_sort_order",
            table: "clinician_state_license",
            columns: new[] { "clinician_id", "sort_order" });

        migrationBuilder.CreateIndex(
            name: "ix_clinician_state_license_clinician_id_status",
            table: "clinician_state_license",
            columns: new[] { "clinician_id", "status" });

        migrationBuilder.CreateIndex(
            name: "ix_clinician_state_license_discipline_id",
            table: "clinician_state_license",
            column: "discipline_id");

        migrationBuilder.CreateIndex(
            name: "ix_clinician_state_license_state_id",
            table: "clinician_state_license",
            column: "state_id");

        migrationBuilder.CreateIndex(
            name: "ix_clinician_state_license_state_id_is_active",
            table: "clinician_state_license",
            columns: new[] { "state_id", "is_active" });

        migrationBuilder.CreateIndex(
            name: "ix_clinician_state_license_status",
            table: "clinician_state_license",
            column: "status");

        migrationBuilder.CreateIndex(
            name: "IX_ClinicianStateLicense_Id",
            table: "clinician_state_license",
            column: "id");

        migrationBuilder.CreateIndex(
            name: "ix_clinician_volunteer_clinician_document_id",
            table: "clinician_volunteer",
            column: "clinician_document_id");

        migrationBuilder.CreateIndex(
            name: "ix_clinician_volunteer_clinician_id",
            table: "clinician_volunteer",
            column: "clinician_id");

        migrationBuilder.CreateIndex(
            name: "ix_clinician_volunteer_clinician_id_sort_order",
            table: "clinician_volunteer",
            columns: new[] { "clinician_id", "sort_order" });

        migrationBuilder.CreateIndex(
            name: "IX_ClinicianVolunteer_Id",
            table: "clinician_volunteer",
            column: "id");

        migrationBuilder.CreateIndex(
            name: "IX_Conversation_Id",
            table: "conversation",
            column: "id");

        migrationBuilder.CreateIndex(
            name: "ix_conversation_job_id",
            table: "conversation",
            column: "job_id");

        migrationBuilder.CreateIndex(
            name: "ix_conversation_last_message_timestamp",
            table: "conversation",
            column: "last_message_timestamp");

        migrationBuilder.CreateIndex(
            name: "ix_conversation_participant_conversation_id",
            table: "conversation_participant",
            column: "conversation_id");

        migrationBuilder.CreateIndex(
            name: "ix_conversation_participant_party_id",
            table: "conversation_participant",
            column: "party_id");

        migrationBuilder.CreateIndex(
            name: "ix_conversation_participant_party_id_conversation_id",
            table: "conversation_participant",
            columns: new[] { "party_id", "conversation_id" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_ConversationParticipant_Id",
            table: "conversation_participant",
            column: "id");

        migrationBuilder.CreateIndex(
            name: "ix_device_token_clinician_id",
            table: "device_token",
            column: "clinician_id");

        migrationBuilder.CreateIndex(
            name: "ix_device_token_clinician_id_is_active",
            table: "device_token",
            columns: new[] { "clinician_id", "is_active" });

        migrationBuilder.CreateIndex(
            name: "ix_device_token_facility_user_id",
            table: "device_token",
            column: "facility_user_id");

        migrationBuilder.CreateIndex(
            name: "ix_device_token_facility_user_id_is_active",
            table: "device_token",
            columns: new[] { "facility_user_id", "is_active" });

        migrationBuilder.CreateIndex(
            name: "ix_device_token_token",
            table: "device_token",
            column: "token",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_DeviceToken_Id",
            table: "device_token",
            column: "id");

        migrationBuilder.CreateIndex(
            name: "ix_discipline_code",
            table: "discipline",
            column: "code",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_Discipline_Id",
            table: "discipline",
            column: "id");

        migrationBuilder.CreateIndex(
            name: "ix_discipline_is_featured",
            table: "discipline",
            column: "is_featured");

        migrationBuilder.CreateIndex(
            name: "ix_discipline_is_featured_sort_order",
            table: "discipline",
            columns: new[] { "is_featured", "sort_order" });

        migrationBuilder.CreateIndex(
            name: "ix_discipline_slug",
            table: "discipline",
            column: "slug",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_Facility_Id",
            table: "facility",
            column: "id");

        migrationBuilder.CreateIndex(
            name: "ix_facility_name",
            table: "facility",
            column: "name");

        migrationBuilder.CreateIndex(
            name: "ix_facility_slug",
            table: "facility",
            column: "slug",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ix_facility_state_id",
            table: "facility",
            column: "state_id");

        migrationBuilder.CreateIndex(
            name: "ix_facility_user_email",
            table: "facility_user",
            column: "email",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ix_facility_user_facility_id",
            table: "facility_user",
            column: "facility_id");

        migrationBuilder.CreateIndex(
            name: "ix_facility_user_facility_id_role_is_active",
            table: "facility_user",
            columns: new[] { "facility_id", "role", "is_active" });

        migrationBuilder.CreateIndex(
            name: "ix_facility_user_role",
            table: "facility_user",
            column: "role");

        migrationBuilder.CreateIndex(
            name: "ix_facility_user_state_id",
            table: "facility_user",
            column: "state_id");

        migrationBuilder.CreateIndex(
            name: "IX_FacilityUser_Id",
            table: "facility_user",
            column: "id");

        migrationBuilder.CreateIndex(
            name: "ix_interview_created_by_facility_user_id",
            table: "interview",
            column: "created_by_facility_user_id");

        migrationBuilder.CreateIndex(
            name: "IX_Interview_Id",
            table: "interview",
            column: "id");

        migrationBuilder.CreateIndex(
            name: "ix_interview_job_application_id",
            table: "interview",
            column: "job_application_id");

        migrationBuilder.CreateIndex(
            name: "ix_interview_job_application_id_round",
            table: "interview",
            columns: new[] { "job_application_id", "round" });

        migrationBuilder.CreateIndex(
            name: "ix_interview_status",
            table: "interview",
            column: "status");

        migrationBuilder.CreateIndex(
            name: "ix_interview_status_scheduled_start",
            table: "interview",
            columns: new[] { "status", "scheduled_start" });

        migrationBuilder.CreateIndex(
            name: "ix_interview_slot_interview_id",
            table: "interview_slot",
            column: "interview_id");

        migrationBuilder.CreateIndex(
            name: "ix_interview_slot_interview_id_proposed_start",
            table: "interview_slot",
            columns: new[] { "interview_id", "proposed_start" });

        migrationBuilder.CreateIndex(
            name: "IX_InterviewSlot_Id",
            table: "interview_slot",
            column: "id");

        migrationBuilder.CreateIndex(
            name: "ix_job_created_by_facility_user_id",
            table: "job",
            column: "created_by_facility_user_id");

        migrationBuilder.CreateIndex(
            name: "ix_job_discipline_id",
            table: "job",
            column: "discipline_id");

        migrationBuilder.CreateIndex(
            name: "ix_job_facility_id",
            table: "job",
            column: "facility_id");

        migrationBuilder.CreateIndex(
            name: "ix_job_facility_id_status_posted_date",
            table: "job",
            columns: new[] { "facility_id", "status", "posted_date" });

        migrationBuilder.CreateIndex(
            name: "IX_Job_Id",
            table: "job",
            column: "id");

        migrationBuilder.CreateIndex(
            name: "ix_job_is_active",
            table: "job",
            column: "is_active");

        migrationBuilder.CreateIndex(
            name: "ix_job_is_active_discipline_id_posted_date",
            table: "job",
            columns: new[] { "is_active", "discipline_id", "posted_date" });

        migrationBuilder.CreateIndex(
            name: "ix_job_is_active_specialty_id_posted_date",
            table: "job",
            columns: new[] { "is_active", "specialty_id", "posted_date" });

        migrationBuilder.CreateIndex(
            name: "ix_job_is_active_state_id_posted_date",
            table: "job",
            columns: new[] { "is_active", "state_id", "posted_date" });

        migrationBuilder.CreateIndex(
            name: "ix_job_is_active_status_posted_date",
            table: "job",
            columns: new[] { "is_active", "status", "posted_date" });

        migrationBuilder.CreateIndex(
            name: "ix_job_job_type_id",
            table: "job",
            column: "job_type_id");

        migrationBuilder.CreateIndex(
            name: "ix_job_latitude_longitude",
            table: "job",
            columns: new[] { "latitude", "longitude" });

        migrationBuilder.CreateIndex(
            name: "ix_job_posted_date",
            table: "job",
            column: "posted_date");

        migrationBuilder.CreateIndex(
            name: "ix_job_reference_id",
            table: "job",
            column: "reference_id",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ix_job_specialty_id",
            table: "job",
            column: "specialty_id");

        migrationBuilder.CreateIndex(
            name: "ix_job_state_id",
            table: "job",
            column: "state_id");

        migrationBuilder.CreateIndex(
            name: "ix_job_status",
            table: "job",
            column: "status");

        migrationBuilder.CreateIndex(
            name: "ix_job_application_clinician_id",
            table: "job_application",
            column: "clinician_id");

        migrationBuilder.CreateIndex(
            name: "ix_job_application_clinician_id_job_id",
            table: "job_application",
            columns: new[] { "clinician_id", "job_id" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ix_job_application_is_archived",
            table: "job_application",
            column: "is_archived");

        migrationBuilder.CreateIndex(
            name: "ix_job_application_is_withdrawn",
            table: "job_application",
            column: "is_withdrawn");

        migrationBuilder.CreateIndex(
            name: "ix_job_application_job_id",
            table: "job_application",
            column: "job_id");

        migrationBuilder.CreateIndex(
            name: "ix_job_application_status",
            table: "job_application",
            column: "status");

        migrationBuilder.CreateIndex(
            name: "IX_JobApplication_Id",
            table: "job_application",
            column: "id");

        migrationBuilder.CreateIndex(
            name: "ix_job_template_created_by_facility_user_id",
            table: "job_template",
            column: "created_by_facility_user_id");

        migrationBuilder.CreateIndex(
            name: "ix_job_template_discipline_id",
            table: "job_template",
            column: "discipline_id");

        migrationBuilder.CreateIndex(
            name: "ix_job_template_facility_id",
            table: "job_template",
            column: "facility_id");

        migrationBuilder.CreateIndex(
            name: "ix_job_template_facility_id_is_deleted_name",
            table: "job_template",
            columns: new[] { "facility_id", "is_deleted", "name" });

        migrationBuilder.CreateIndex(
            name: "ix_job_template_job_type_id",
            table: "job_template",
            column: "job_type_id");

        migrationBuilder.CreateIndex(
            name: "ix_job_template_specialty_id",
            table: "job_template",
            column: "specialty_id");

        migrationBuilder.CreateIndex(
            name: "ix_job_template_state_id",
            table: "job_template",
            column: "state_id");

        migrationBuilder.CreateIndex(
            name: "IX_JobTemplate_Id",
            table: "job_template",
            column: "id");

        migrationBuilder.CreateIndex(
            name: "ix_job_type_name",
            table: "job_type",
            column: "name",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ix_job_type_slug",
            table: "job_type",
            column: "slug",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_JobType_Id",
            table: "job_type",
            column: "id");

        migrationBuilder.CreateIndex(
            name: "ix_message_conversation_id",
            table: "message",
            column: "conversation_id");

        migrationBuilder.CreateIndex(
            name: "ix_message_conversation_id_sent_timestamp",
            table: "message",
            columns: new[] { "conversation_id", "sent_timestamp" });

        migrationBuilder.CreateIndex(
            name: "IX_Message_Id",
            table: "message",
            column: "id");

        migrationBuilder.CreateIndex(
            name: "ix_message_sender_party_id",
            table: "message",
            column: "sender_party_id");

        migrationBuilder.CreateIndex(
            name: "ix_news_article_is_published_post_date",
            table: "news_article",
            columns: new[] { "is_published", "post_date" });

        migrationBuilder.CreateIndex(
            name: "ix_news_article_post_date",
            table: "news_article",
            column: "post_date");

        migrationBuilder.CreateIndex(
            name: "ix_news_article_slug",
            table: "news_article",
            column: "slug",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_NewsArticle_Id",
            table: "news_article",
            column: "id");

        migrationBuilder.CreateIndex(
            name: "ix_offer_created_by_facility_user_id",
            table: "offer",
            column: "created_by_facility_user_id");

        migrationBuilder.CreateIndex(
            name: "IX_Offer_Id",
            table: "offer",
            column: "id");

        migrationBuilder.CreateIndex(
            name: "ix_offer_job_application_id",
            table: "offer",
            column: "job_application_id");

        migrationBuilder.CreateIndex(
            name: "ix_offer_job_application_id_status",
            table: "offer",
            columns: new[] { "job_application_id", "status" });

        migrationBuilder.CreateIndex(
            name: "ix_offer_status",
            table: "offer",
            column: "status");

        migrationBuilder.CreateIndex(
            name: "ix_offer_status_expires_on",
            table: "offer",
            columns: new[] { "status", "expires_on" });

        migrationBuilder.CreateIndex(
            name: "ix_party_clinician_id",
            table: "party",
            column: "clinician_id",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ix_party_facility_user_id",
            table: "party",
            column: "facility_user_id",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_Party_Id",
            table: "party",
            column: "id");

        migrationBuilder.CreateIndex(
            name: "ix_password_reset_token_clinician_id",
            table: "password_reset_token",
            column: "clinician_id");

        migrationBuilder.CreateIndex(
            name: "ix_password_reset_token_clinician_id_expires_at",
            table: "password_reset_token",
            columns: new[] { "clinician_id", "expires_at" });

        migrationBuilder.CreateIndex(
            name: "ix_password_reset_token_facility_user_id",
            table: "password_reset_token",
            column: "facility_user_id");

        migrationBuilder.CreateIndex(
            name: "ix_password_reset_token_facility_user_id_expires_at",
            table: "password_reset_token",
            columns: new[] { "facility_user_id", "expires_at" });

        migrationBuilder.CreateIndex(
            name: "ix_password_reset_token_token_hash",
            table: "password_reset_token",
            column: "token_hash",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_PasswordResetToken_Id",
            table: "password_reset_token",
            column: "id");

        migrationBuilder.CreateIndex(
            name: "IX_Region_Id",
            table: "region",
            column: "id");

        migrationBuilder.CreateIndex(
            name: "ix_region_name",
            table: "region",
            column: "name",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ix_region_slug",
            table: "region",
            column: "slug",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ix_saved_job_clinician_id",
            table: "saved_job",
            column: "clinician_id");

        migrationBuilder.CreateIndex(
            name: "ix_saved_job_clinician_id_job_id",
            table: "saved_job",
            columns: new[] { "clinician_id", "job_id" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ix_saved_job_job_id",
            table: "saved_job",
            column: "job_id");

        migrationBuilder.CreateIndex(
            name: "IX_SavedJob_Id",
            table: "saved_job",
            column: "id");

        migrationBuilder.CreateIndex(
            name: "ix_saved_search_clinician_id",
            table: "saved_search",
            column: "clinician_id");

        migrationBuilder.CreateIndex(
            name: "IX_SavedSearch_Id",
            table: "saved_search",
            column: "id");

        migrationBuilder.CreateIndex(
            name: "ix_specialty_discipline_id",
            table: "specialty",
            column: "discipline_id");

        migrationBuilder.CreateIndex(
            name: "IX_Specialty_Id",
            table: "specialty",
            column: "id");

        migrationBuilder.CreateIndex(
            name: "ix_specialty_is_featured",
            table: "specialty",
            column: "is_featured");

        migrationBuilder.CreateIndex(
            name: "ix_specialty_is_featured_demand_weight",
            table: "specialty",
            columns: new[] { "is_featured", "demand_weight" });

        migrationBuilder.CreateIndex(
            name: "ix_specialty_name",
            table: "specialty",
            column: "name");

        migrationBuilder.CreateIndex(
            name: "ix_specialty_slug",
            table: "specialty",
            column: "slug",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ix_state_abbr",
            table: "state",
            column: "abbr",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_State_Id",
            table: "state",
            column: "id");

        migrationBuilder.CreateIndex(
            name: "ix_state_is_job_location",
            table: "state",
            column: "is_job_location");

        migrationBuilder.CreateIndex(
            name: "ix_state_name",
            table: "state",
            column: "name");

        migrationBuilder.CreateIndex(
            name: "ix_state_region_id",
            table: "state",
            column: "region_id");

        migrationBuilder.CreateIndex(
            name: "ix_state_slug",
            table: "state",
            column: "slug",
            unique: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "clinician_achievement");

        migrationBuilder.DropTable(
            name: "clinician_award");

        migrationBuilder.DropTable(
            name: "clinician_certification");

        migrationBuilder.DropTable(
            name: "clinician_committee");

        migrationBuilder.DropTable(
            name: "clinician_community_activity");

        migrationBuilder.DropTable(
            name: "clinician_education");

        migrationBuilder.DropTable(
            name: "clinician_employment");

        migrationBuilder.DropTable(
            name: "clinician_fellowship");

        migrationBuilder.DropTable(
            name: "clinician_internship");

        migrationBuilder.DropTable(
            name: "clinician_language");

        migrationBuilder.DropTable(
            name: "clinician_membership");

        migrationBuilder.DropTable(
            name: "clinician_presentation");

        migrationBuilder.DropTable(
            name: "clinician_publication");

        migrationBuilder.DropTable(
            name: "clinician_reference");

        migrationBuilder.DropTable(
            name: "clinician_research");

        migrationBuilder.DropTable(
            name: "clinician_residency");

        migrationBuilder.DropTable(
            name: "clinician_skill");

        migrationBuilder.DropTable(
            name: "clinician_state_license");

        migrationBuilder.DropTable(
            name: "clinician_volunteer");

        migrationBuilder.DropTable(
            name: "conversation_participant");

        migrationBuilder.DropTable(
            name: "device_token");

        migrationBuilder.DropTable(
            name: "interview_slot");

        migrationBuilder.DropTable(
            name: "job_template");

        migrationBuilder.DropTable(
            name: "message");

        migrationBuilder.DropTable(
            name: "news_article");

        migrationBuilder.DropTable(
            name: "offer");

        migrationBuilder.DropTable(
            name: "password_reset_token");

        migrationBuilder.DropTable(
            name: "saved_job");

        migrationBuilder.DropTable(
            name: "saved_search");

        migrationBuilder.DropTable(
            name: "clinician_document");

        migrationBuilder.DropTable(
            name: "interview");

        migrationBuilder.DropTable(
            name: "conversation");

        migrationBuilder.DropTable(
            name: "party");

        migrationBuilder.DropTable(
            name: "job_application");

        migrationBuilder.DropTable(
            name: "clinician");

        migrationBuilder.DropTable(
            name: "job");

        migrationBuilder.DropTable(
            name: "facility_user");

        migrationBuilder.DropTable(
            name: "job_type");

        migrationBuilder.DropTable(
            name: "specialty");

        migrationBuilder.DropTable(
            name: "facility");

        migrationBuilder.DropTable(
            name: "discipline");

        migrationBuilder.DropTable(
            name: "state");

        migrationBuilder.DropTable(
            name: "region");
    }
}
