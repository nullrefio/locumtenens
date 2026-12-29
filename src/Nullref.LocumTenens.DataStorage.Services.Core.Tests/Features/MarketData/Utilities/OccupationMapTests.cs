using Nullref.LocumTenens.DataStorage.Services.Core.Features.MarketData.Utilities;
using Nullref.LocumTenens.Infrastructure;
using Nullref.LocumTenens.MockData;

namespace Nullref.LocumTenens.DataStorage.Services.Core.Tests.Features.MarketData.Utilities;

/// <summary>
/// The specialty and credential to BLS occupation map (D8). A coverage test lists what is left unmapped so that adding a
/// credential or specialty without deciding its occupation is a visible change, never a silent gap.
/// </summary>
public class OccupationMapTests : MarketDataTestBase
{
    public OccupationMapTests(ITestOutputHelper outputHelper) : base(outputHelper)
    {
    }

    [Theory]
    [InlineData("Physician", "anesthesiology", "29-1211")]
    [InlineData("Physician", "pediatric-anesthesiology", "29-1211")]
    [InlineData("Physician", "emergency-medicine", "29-1214")]
    [InlineData("Physician", "family-practice", "29-1215")]
    [InlineData("Physician", "internal-medicine", "29-1216")]
    [InlineData("Physician", "obstetrics-and-gynecology", "29-1218")]
    [InlineData("Physician", "pediatrics", "29-1221")]
    [InlineData("Physician", "psychiatry", "29-1223")]
    [InlineData("Physician", "child-and-adolescent-psychiatry", "29-1223")]
    [InlineData("Physician", "radiology", "29-1224")]
    [InlineData("Physician", "neuroradiology", "29-1224")]
    [InlineData("Physician", "ophthalmology", "29-1241")]
    [InlineData("Physician", "orthopedic-surgery", "29-1242")]
    [InlineData("Physician", "general-surgery", "29-1249")]
    [InlineData("Physician", "urology", "29-1249")]
    [InlineData("Physician", "pain-management", "29-1229")]
    [InlineData("Physician", "hematology", "29-1229")]
    [InlineData("CRNA", "crna", "29-1151")]
    [InlineData("NP", "family-practice", "29-1171")]
    [InlineData("DNP", "family-practice", "29-1171")]
    [InlineData("PA", "orthopedic-surgery", "29-1071")]
    [InlineData("PsyD", "psychology", "19-3033")]
    [InlineData("LCSW", "social-work", "21-1022")]
    [InlineData("AuD", "audiology", "29-1181")]
    [InlineData("DDS", "dentistry", "29-1021")]
    [InlineData("DPM", "podiatry", "29-1081")]
    public void SocFor_MapsTheCredentialAndSpecialty(string discipline, string specialty, string soc)
    {
        Assert.Equal(soc, OccupationMap.SocFor(discipline, specialty));
        Assert.Equal(soc, MarketProfessionMap.SocCodeFor(discipline, specialty));
    }

    [Theory]
    [InlineData(null, "anesthesiology")]
    [InlineData("", "anesthesiology")]
    [InlineData("BCBA", "behavior-analysis")]
    [InlineData("CAA", "anesthesiology")]
    [InlineData("MP", "medical-physics")]
    public void SocFor_IsNullWhereNoOccupationFits(string? discipline, string specialty)
    {
        Assert.Null(OccupationMap.SocFor(discipline, specialty));
    }

    [Fact]
    public void SocFor_AgreesWithTheProfessionsTheMarketPagesOffer()
    {
        // Where a posting counts as an offered profession, the occupation is that profession's own.
        foreach (var specialty in TaxonomyData.Specialties.Where(x => x.DisciplineCode == "Physician"))
        {
            var profession = MarketProfessionMap.FindForPosting("Physician", specialty.Slug);
            if (profession is null) continue;
            Assert.True(profession.SocCode == OccupationMap.SocFor("Physician", specialty.Slug),
                $"{specialty.Slug}: counted as {profession.Key} ({profession.SocCode}) but mapped to {OccupationMap.SocFor("Physician", specialty.Slug)}.");
        }

        foreach (var profession in MarketProfessionMap.All.Where(x => x.SpecialtySlugs.Length == 0))
            foreach (var code in profession.DisciplineCodes)
                Assert.Equal(profession.SocCode, OccupationMap.SocFor(code, null));
    }

    [Fact]
    public void EverySocTheMapCanReturn_HasWageRowsNationallyAndInTheLoadedData()
    {
        var wageCodes = context.OccupationWage.Where(x => x.StateId == null).Select(x => x.SocCode).ToHashSet();

        foreach (var soc in OccupationMap.AllSocCodes.Append(OccupationMap.AllHealthcarePractitioners))
            Assert.True(wageCodes.Contains(soc), $"{soc}: no national BLS row in the loaded wage file.");
    }

    [Fact]
    public void Coverage_EveryPhysicianSpecialtyHasAnOccupation_AndTheUnmappedCredentialsAreTheKnownOnes()
    {
        var unmappedSpecialties = TaxonomyData.Specialties
            .Where(x => x.DisciplineCode == "Physician" && OccupationMap.SocFor("Physician", x.Slug) is null)
            .Select(x => x.Slug)
            .ToList();
        Assert.Empty(unmappedSpecialties);

        // Credentials with no BLS occupation on the wage file: no panel and no wage scaling for them, by decision, not by omission.
        var unmappedCredentials = TaxonomyData.Disciplines
            .Where(x => OccupationMap.SocFor(x.Code, "any-specialty") is null)
            .Select(x => x.Code)
            .Order()
            .ToList();
        Assert.Equal(
            ["Assistant", "BCBA", "CAA", "CCP", "CMD", "CNS", "EdD", "LCPC", "LMFT", "LMHC", "LPC", "MP", "Other", "Path Asst", "QMP", "RDH", "ScD", "SFA", "Student"],
            unmappedCredentials);
    }
}
