using Nullref.LocumTenens.DataStorage.Services.Core.Features.Job.Models;
using Nullref.LocumTenens.DataStorage.Services.Core.Features.Job.Services;
using Nullref.LocumTenens.DataStorage.Services.Core.Features.SavedSearch.Models;
using Nullref.LocumTenens.DataStorage.Services.Core.Features.SavedSearch.Services;

namespace Nullref.LocumTenens.DataStorage.Services.Core.Tests.Features.SavedSearch.Services;

/// <summary>
/// Saved searches — a stored <see cref="JobListQueryModel"/> plus a badge counting what has been
/// posted since the clinician last opened it.
/// </summary>
public class SavedSearchServiceTests : TestBase
{
    private readonly SavedSearchService _sut;
    private readonly DbEntity.Clinician _clinician;

    public SavedSearchServiceTests(ITestOutputHelper outputHelper) : base(outputHelper)
    {
        _sut = GetService<SavedSearchService>(new FakeNotificationService(), GetService<JobService>(new FakeLocationLookupService()));
        _clinician = context.Clinician.AsNoTracking().First();
        SignInAs(_clinician.Id);
    }

    [Fact]
    public async Task Create_StoresTheQuery_AndItRoundTripsThroughJson()
    {
        var specialty = context.Specialty.AsNoTracking().OrderBy(x => x.Name).First();

        var created = await _sut.Create(new WriteSavedSearchModel
        {
            Name = "Anything in my specialty",
            Query = new JobListQueryModel { SpecialtyFilter = [specialty.Id] },
        });
        context.ChangeTracker.Clear();

        var results = await _sut.GetResults(created.SavedSearchId);

        Assert.NotEmpty(results.Items);
        Assert.All(results.Items, x => Assert.Equal(specialty.Id, x.SpecialtyId));
    }

    [Fact]
    public async Task Get_ReturnsOnlyTheCallersOwn()
    {
        await _sut.Create(new WriteSavedSearchModel { Name = "Mine", Query = new JobListQueryModel() });
        context.ChangeTracker.Clear();

        var other = AddClinician();
        SignInAs(other.Id);

        var theirs = await _sut.Get();
        Assert.DoesNotContain(theirs.Items, x => x.Name == "Mine");
    }

    [Fact]
    public async Task Update_IsRefusedOnAnotherCliniciansSavedSearch()
    {
        var created = await _sut.Create(new WriteSavedSearchModel { Name = "Mine", Query = new JobListQueryModel() });
        context.ChangeTracker.Clear();

        var other = AddClinician();
        SignInAs(other.Id);

        await Assert.ThrowsAsync<EntityNotFoundException>(
            () => _sut.Update(created.SavedSearchId, new WriteSavedSearchModel
            {
                Name = "Hijacked",
                Query = new JobListQueryModel(),
            }));
    }

    [Fact]
    public async Task Delete_IsRefusedOnAnotherCliniciansSavedSearch()
    {
        var created = await _sut.Create(new WriteSavedSearchModel { Name = "Mine", Query = new JobListQueryModel() });
        context.ChangeTracker.Clear();

        var other = AddClinician();
        SignInAs(other.Id);

        await Assert.ThrowsAsync<EntityNotFoundException>(() => _sut.Delete(created.SavedSearchId));
        Assert.True(context.SavedSearch.Any(x => x.Id == created.SavedSearchId));
    }

    [Fact]
    public async Task Delete_RemovesTheCallersOwn()
    {
        var created = await _sut.Create(new WriteSavedSearchModel { Name = "Temporary", Query = new JobListQueryModel() });
        context.ChangeTracker.Clear();

        await _sut.Delete(created.SavedSearchId);
        context.ChangeTracker.Clear();

        Assert.False(context.SavedSearch.Any(x => x.Id == created.SavedSearchId));
    }

    /// <summary>
    /// The badge counts jobs posted from the moment the search was saved, not the entire back
    /// catalog it happens to match — otherwise every new saved search would open with a four-digit
    /// "new" count and mean nothing.
    /// </summary>
    [Fact]
    public async Task Create_StartsWithNoNewMatches()
    {
        var created = await _sut.Create(new WriteSavedSearchModel
        {
            Name = "Everything",
            Query = new JobListQueryModel(),
        });

        Assert.Equal(0, created.NewMatchCount);
    }

    /// <summary>
    /// Running the saved search is what clears its badge — the ordinary job search with the same
    /// filters does not, so the count only drops because the clinician actually opened it.
    /// </summary>
    [Fact]
    public async Task GetResults_ClearsTheBadge()
    {
        var created = await _sut.Create(new WriteSavedSearchModel
        {
            Name = "Everything",
            Query = new JobListQueryModel(),
        });
        context.ChangeTracker.Clear();

        // Backdate the watermark so the whole catalog counts as new.
        var tracked = context.SavedSearch.Find(created.SavedSearchId)!;
        tracked.LastMatchTimestamp = DateTime.UtcNow.AddYears(-5);
        await context.SaveChangesAsync();
        context.ChangeTracker.Clear();

        Assert.True((await _sut.Get()).Items.Single(x => x.SavedSearchId == created.SavedSearchId).NewMatchCount > 0);

        await _sut.GetResults(created.SavedSearchId);
        context.ChangeTracker.Clear();

        Assert.Equal(
            0,
            (await _sut.Get()).Items.Single(x => x.SavedSearchId == created.SavedSearchId).NewMatchCount);
    }

    /// <summary>
    /// The cap exists so a runaway client cannot turn one account's sidebar into an unbounded list.
    /// </summary>
    [Fact]
    public async Task Create_RefusesPastTheCap()
    {
        for (var i = 0; i < 50; i++)
        {
            try
            {
                await _sut.Create(new WriteSavedSearchModel { Name = $"Search {i}", Query = new JobListQueryModel() });
                context.ChangeTracker.Clear();
            }
            catch (EntityInUseException)
            {
                // Hit the cap, which is the point of the test.
                Assert.True(i > 0, "The cap must allow at least one saved search.");
                return;
            }
        }

        Assert.Fail("Saved searches are uncapped — a client could add them without limit.");
    }
}
