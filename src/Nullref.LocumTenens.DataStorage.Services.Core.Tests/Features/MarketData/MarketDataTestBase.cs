namespace Nullref.LocumTenens.DataStorage.Services.Core.Tests.Features.MarketData;

/// <summary>
/// The fixture for the market data tests: the base fixture's taxonomy and then the real, embedded public
/// aggregates loaded by <see cref="MockDataSeeder.SeedMarketData"/> — the same loader the demo seeder runs, so
/// the tests read the numbers the pages show. The base fixture's ten jobs are deactivated, so every demo
/// posting count a test asserts is a count of rows it created.
/// </summary>
public abstract class MarketDataTestBase : TestBase
{
    /// <param name="facilityLevel">True also loads the hospital and nursing-home tables (about 65,000 rows); only the tests that read them need it.</param>
    protected MarketDataTestBase(ITestOutputHelper outputHelper, bool facilityLevel = false) : base(outputHelper)
    {
        foreach (var job in context.Job.ToList())
            job.IsActive = false;
        context.SaveChanges();

        MockDataSeeder.SeedMarketData(context, facilityLevel: facilityLevel);
        context.ChangeTracker.Clear();
    }

    protected DbEntity.State StateByAbbr(string abbr) => context.State.AsNoTracking().First(x => x.Abbr == abbr);

    /// <summary>Adds <paramref name="count"/> open, published postings in a state, in a credential and specialty.</summary>
    protected void AddPostings(int count, string disciplineCode, string specialtySlug, string stateAbbr)
    {
        var discipline = context.Discipline.AsNoTracking().First(x => x.Code == disciplineCode);
        var specialty = context.Specialty.AsNoTracking().First(x => x.Slug == specialtySlug);
        var state = StateByAbbr(stateAbbr);
        for (var i = 0; i < count; i++)
        {
            var job = AddJob(Facility.Id, specialtyId: specialty.Id, disciplineId: discipline.Id);
            job.StateId = state.Id;
        }

        context.SaveChanges();
        context.ChangeTracker.Clear();
    }
}
