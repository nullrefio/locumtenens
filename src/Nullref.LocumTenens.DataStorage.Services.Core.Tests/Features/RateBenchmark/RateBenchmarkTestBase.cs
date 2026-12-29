namespace Nullref.LocumTenens.DataStorage.Services.Core.Tests.Features.RateBenchmark;

/// <summary>
/// The fixture for the Rate Benchmarks tests: a context in which the only open postings are the ones a
/// test adds. The base fixture's ten jobs are deactivated in the constructor, so every count a test
/// asserts is a count of rows it created.
/// </summary>
public abstract class RateBenchmarkTestBase : TestBase
{
    protected readonly RateBenchmarkSettings Settings = new() { MinimumPostings = 5 };

    protected readonly DbEntity.State Ohio;
    protected readonly DbEntity.State Texas;
    protected readonly DbEntity.Specialty SpecialtyA;
    protected readonly DbEntity.Specialty SpecialtyB;

    protected RateBenchmarkTestBase(ITestOutputHelper outputHelper) : base(outputHelper)
    {
        foreach (var job in context.Job.ToList())
            job.IsActive = false;
        context.SaveChanges();

        Ohio = context.State.AsNoTracking().First(x => x.Abbr == "OH");
        Texas = context.State.AsNoTracking().First(x => x.Abbr == "TX");

        // Two specialties that sit under different credentials, so a credential-level cell and a
        // specialty-level cell are never the same set of postings.
        var specialties = context.Specialty.AsNoTracking().OrderBy(x => x.Name).ToList();
        SpecialtyA = specialties[0];
        SpecialtyB = specialties.First(x => x.DisciplineId != SpecialtyA.DisciplineId);
        context.ChangeTracker.Clear();
    }

    /// <summary>Adds <paramref name="count"/> open, published postings with one pay figure (or band).</summary>
    protected List<DbEntity.Job> AddPostings(
        int count,
        DbEntity.Specialty specialty,
        DbEntity.State state,
        CompUnitConstants unit,
        decimal low,
        decimal? high = null,
        Guid? facilityId = null)
    {
        var jobs = new List<DbEntity.Job>();
        for (var i = 0; i < count; i++)
        {
            var job = AddJob(facilityId ?? Facility.Id, specialtyId: specialty.Id);
            job.StateId = state.Id;
            job.CompUnit = unit;
            job.CompValue = low;
            job.CompValueMax = high;
            jobs.Add(job);
        }

        context.SaveChanges();
        context.ChangeTracker.Clear();
        return jobs;
    }

    /// <summary>Writes one snapshot cell directly, for the read tests that do not need the job.</summary>
    protected DbEntity.PayRateSnapshot AddCell(
        DateTime day,
        DbEntity.Discipline? discipline,
        DbEntity.Specialty? specialty,
        DbEntity.State? state,
        CompUnitConstants unit,
        int postings,
        decimal p25,
        decimal median,
        decimal p75)
    {
        var cell = new DbEntity.PayRateSnapshot
        {
            SnapshotDate = day.Date,
            DisciplineId = discipline?.Id,
            SpecialtyId = specialty?.Id,
            StateId = state?.Id,
            CompUnit = unit,
            PostingCount = postings,
            P25 = p25,
            Median = median,
            P75 = p75,
        };
        context.PayRateSnapshot.Add(cell);
        context.SaveChanges();
        context.ChangeTracker.Clear();
        return cell;
    }

    protected DbEntity.Discipline DisciplineOf(DbEntity.Specialty specialty)
        => context.Discipline.AsNoTracking().First(x => x.Id == specialty.DisciplineId);
}
