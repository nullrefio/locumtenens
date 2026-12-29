using System.Security.Cryptography;
using System.Text;

namespace Nullref.LocumTenens.DataStorage.Services.Core.Tests.Features.MarketData.Services;

/// <summary>
/// The demo's public URLs must survive a reseed, whatever the seeder learns to do. A job link is
/// <c>/{specialty}-jobs/{discipline}/{state}/job-{referenceId}</c> and a facility's is <c>/facilities/{slug}</c>;
/// both are drawn from the one seeded generator, so anything that adds or removes a draw on that generator
/// renames every job after it. Placing jobs at real ZIPs (phase 2) therefore consumes the same draws as before and
/// picks the ZIP from a separate generator; this test pins the result.
/// </summary>
/// <remarks>
/// The digests below were taken from the seeder <b>before</b> that change, at <c>jobsPerWeightUnit: 1</c>. If one
/// fails, a URL has changed: that is a decision (printed mailers and the docs name real jobs), not a test to update.
/// Titles and cities are in the digest because the title is built from the city, and the city must not move either.
/// </remarks>
public class SeededUrlStabilityTests
{
    private const int JobsPerWeightUnit = 1;

    // Taken from the pre-change seeder.
    private const string JobDigest = "4127A70EA9715D96374DE1DD1AE743680CE15D3899295764285757D7AE48A29A";
    private const string FacilitySlugDigest = "46D66F44D846367BA04006A4302384AD370A4F8912FE4BC23CC9FD680A466A90";
    private const int JobCount = 831;

    private readonly ITestOutputHelper _output;

    public SeededUrlStabilityTests(ITestOutputHelper output) => _output = output;

    private static DataContext SeedFull()
    {
        var options = new DbContextOptionsBuilder<DataContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .ConfigureWarnings(w => w.Ignore(Microsoft.EntityFrameworkCore.Diagnostics.InMemoryEventId.TransactionIgnoredWarning))
            .Options;
        var context = new DataContext(new ContextStartup("test-user"), options);
        MockDataSeeder.Seed(context, purgeData: false, jobsPerWeightUnit: JobsPerWeightUnit);
        return context;
    }

    private static string Digest(IEnumerable<string> lines) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(string.Join('\n', lines))));

    [Fact]
    public void EveryJobUrlAndFacilitySlugIsTheOneTheSeederAlwaysProduced()
    {
        using var context = SeedFull();

        var jobs = (from j in context.Job.AsNoTracking()
                    join s in context.Specialty on j.SpecialtyId equals s.Id
                    join d in context.Discipline on j.DisciplineId equals d.Id
                    join st in context.State on j.StateId equals st.Id
                    select new { j.ReferenceId, Spec = s.Slug, Disc = d.Slug, State = st.Slug, j.Title, j.City })
            .ToList()
            .OrderBy(x => x.ReferenceId, StringComparer.Ordinal)
            .Select(x => $"{x.ReferenceId}|{x.Spec}|{x.Disc}|{x.State}|{x.Title}|{x.City}")
            .ToList();
        var facilities = context.Facility.AsNoTracking().Select(x => x.Slug).ToList().OrderBy(x => x, StringComparer.Ordinal).ToList();

        var jobDigest = Digest(jobs);
        var facilityDigest = Digest(facilities);
        _output.WriteLine($"jobs={jobs.Count} jobDigest={jobDigest} facilityDigest={facilityDigest}");

        Assert.Equal(JobCount, jobs.Count);
        Assert.Equal(JobDigest, jobDigest);
        Assert.Equal(FacilitySlugDigest, facilityDigest);
    }
}
