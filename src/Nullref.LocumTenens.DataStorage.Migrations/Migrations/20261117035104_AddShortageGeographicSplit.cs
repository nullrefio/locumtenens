using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Nullref.LocumTenens.DataStorage.Migrations.Migrations;

/// <summary>
/// Splits the county shortage-area score into the geographic part (what the badge, the filter and the county map use)
/// and the population-group or facility part, and records whether a geographic designation covers the whole county.
/// A database loaded before this has these columns null until the market data is reloaded.
/// </summary>
[DbContext(typeof(DataMigrationContext))]
[Migration("20261117035104_AddShortageGeographicSplit")]
public partial class AddShortageGeographicSplit : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<int>(
            name: "geographic_coverage",
            table: "shortage_area_county",
            type: "integer",
            nullable: true);

        migrationBuilder.AddColumn<int>(
            name: "geographic_max_score",
            table: "shortage_area_county",
            type: "integer",
            nullable: true);

        migrationBuilder.AddColumn<int>(
            name: "other_max_score",
            table: "shortage_area_county",
            type: "integer",
            nullable: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(
            name: "geographic_coverage",
            table: "shortage_area_county");

        migrationBuilder.DropColumn(
            name: "geographic_max_score",
            table: "shortage_area_county");

        migrationBuilder.DropColumn(
            name: "other_max_score",
            table: "shortage_area_county");
    }
}
