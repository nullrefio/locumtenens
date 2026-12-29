using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Nullref.LocumTenens.DataStorage.Migrations.Migrations;

/// <summary>
/// Adds the Medicare payment class to the hospital table. <c>rural_urban</c> now holds the geographic class, because the
/// cost report's own rural/urban field is a payment class that many metro hospitals reclassify out of. Reseed to refill both.
/// </summary>
[DbContext(typeof(DataMigrationContext))]
[Migration("20261117050103_AddHospitalMedicareRuralClass")]
public partial class AddHospitalMedicareRuralClass : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>(
            name: "medicare_rural_class",
            table: "hospital_contract_labor",
            type: "character varying(10)",
            maxLength: 10,
            nullable: true,
            collation: "ci_collation");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(
            name: "medicare_rural_class",
            table: "hospital_contract_labor");
    }
}
