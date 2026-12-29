namespace Nullref.LocumTenens.DataStorage.Services.Core.Tests.Features.MarketData.Services;

/// <summary>
/// The seeder's market data loader: row counts match the build script's manifest, a second run changes
/// nothing, an edit to a row is healed, and a blank in a file stays a blank. (That the loader is never rebased
/// is structural — <c>RebaseTimestampsToToday</c> names its tables and these are not among them.)
/// </summary>
public class MarketDataLoaderTests : MarketDataTestBase
{
    public MarketDataLoaderTests(ITestOutputHelper outputHelper) : base(outputHelper, facilityLevel: true)
    {
    }

    private Dictionary<string, int> Counts() => new()
    {
        ["source"] = context.MarketDataSource.Count(),
        ["hrsa-projections"] = context.WorkforceProjection.Count(),
        ["bls-oews"] = context.OccupationWage.Count(),
        ["bea-rpp"] = context.PriceParity.Count(),
        ["cms-cost-report"] = context.HospitalContractLaborState.Count(),
        ["cms-pbj"] = context.NursingHomeStaffingState.Count(),
        ["indeed-postings"] = context.PostingsIndex.Count(),
        ["hrsa-hpsa"] = context.ShortageAreaCounty.Count(),
        ["census-county"] = context.CountyProfile.Count(),
        ["cms-cost-report/hospitals"] = context.HospitalContractLabor.Count(),
        ["cms-pbj/homes"] = context.NursingHomeStaffing.Count(),
        // Not a table: the ZIP list is an embedded resource of Infrastructure, and the map geometry is one file per
        // state on the website, drawn from the same Census county list as the profile table.
        ["geonames-zip"] = ZipPlaceIndex.Count,
        ["census-boundaries"] = context.CountyProfile.Count(),
    };

    [Fact]
    public void EveryTableHoldsExactlyTheRowsTheManifestSays()
    {
        var counts = Counts();

        foreach (var source in context.MarketDataSource.ToList())
            Assert.Equal(source.RowCount, counts[source.Key]);
        Assert.Equal(5960, counts["cms-cost-report/hospitals"]);
        Assert.Equal(57780, counts["cms-pbj/homes"]);
        Assert.Equal(10, counts["source"]);
    }

    [Fact]
    public void Loading_IsIdempotent()
    {
        var before = Counts();

        MockDataSeeder.SeedMarketData(context);
        MockDataSeeder.SeedMarketData(context);

        Assert.Equal(before, Counts());
    }

    [Fact]
    public void Loading_HealsARowThatWasEdited_AndLeavesTheNationalRowsUnique()
    {
        var nursing = context.NursingHomeStaffingState.First();
        nursing.RnHours = 1;
        context.SaveChanges();
        context.ChangeTracker.Clear();

        MockDataSeeder.SeedMarketData(context);

        Assert.NotEqual(1m, context.NursingHomeStaffingState.AsNoTracking().First(x => x.Id == nursing.Id).RnHours);
        var national = context.WorkforceProjection.Where(x => x.StateId == null).ToList()
            .GroupBy(x => new { x.Profession, x.Rurality, x.Year });
        Assert.All(national, g => Assert.Single(g));
    }

    [Fact]
    public void ABlankInTheFiles_IsStoredAsNull_NeverAsZero()
    {
        // BLS prints no median where it is top-coded or withheld; the loader keeps that as null with its reason.
        Assert.DoesNotContain(context.WorkforceProjection, x => x.Adequacy == 0m);
        Assert.Contains(context.OccupationWage, x => x.AnnualMedian == null && x.MedianNote != null);
        Assert.DoesNotContain(context.OccupationWage, x => x.AnnualMedian == 0m);
    }

    [Fact]
    public void HospitalRuralUrban_IsGeography_NotTheMedicarePaymentClass()
    {
        // A Houston and a Dallas teaching hospital are paid as rural by Medicare but are not rural places.
        foreach (var name in new[] { "MEMORIAL HERMANN TEXAS MEDICAL CNTR", "UT SOUTHWESTERN UNIVERSITY HOSP" })
        {
            var h = context.HospitalContractLabor.AsNoTracking().Single(x => x.Name == name);
            Assert.Equal("Urban", h.RuralUrban);
            Assert.Equal("Rural", h.MedicareRuralClass);
        }

        var all = context.HospitalContractLabor.AsNoTracking().ToList();
        Assert.DoesNotContain(all, x => x.RuralUrban == null);
        Assert.InRange(all.Count(x => x.RuralUrban == "Rural"), 1900, 1990);
        Assert.InRange(all.Count(x => x.RuralUrban != x.MedicareRuralClass && x.MedicareRuralClass != null), 800, 900);
    }

    [Fact]
    public void TheNationalRowIsAStateIdOfNull()
    {
        Assert.Contains(context.WorkforceProjection, x => x.StateId == null);
        Assert.Contains(context.OccupationWage, x => x.StateId == null);
        Assert.Contains(context.PriceParity, x => x.StateId == null && x.AllItems == 100m);
    }
}
