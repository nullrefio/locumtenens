using Nullref.LocumTenens.DataStorage.Services.Core.Features.StaticData.Services;

namespace Nullref.LocumTenens.DataStorage.Services.Core.Tests.Features.StaticData.Services;

/// <summary>
/// The taxonomy endpoints. Every SEO landing page, every filter sidebar and every nav dropdown on
/// the website is built from these five lists, so their shape is a public contract in a way that
/// most of this layer is not.
/// </summary>
public class StaticDataServiceTests : TestBase
{
    private readonly StaticDataService _sut;

    public StaticDataServiceTests(ITestOutputHelper outputHelper) : base(outputHelper)
    {
        _sut = GetService<StaticDataService>();
    }

    [Fact]
    public async Task GetDisciplines_ReturnsEveryDiscipline_WithSlugs()
    {
        var result = await _sut.GetDisciplines();

        Assert.Equal(context.Discipline.Count(), result.Items.Count);
        Assert.All(result.Items, x => Assert.False(string.IsNullOrWhiteSpace(x.Slug)));
    }

    [Fact]
    public async Task GetSpecialties_ReturnsEverySpecialty_EachAttachedToADiscipline()
    {
        var result = await _sut.GetSpecialties();

        Assert.Equal(context.Specialty.Count(), result.Items.Count);
        Assert.All(result.Items, x => Assert.NotEqual(Guid.Empty, x.DisciplineId));
        Assert.All(result.Items, x => Assert.False(string.IsNullOrWhiteSpace(x.Discipline)));
    }

    /// <summary>
    /// The slug is the URL. Two specialties sharing one would make <c>/{slug}-jobs</c> ambiguous,
    /// and the page that lost the coin toss would be unreachable.
    /// </summary>
    [Fact]
    public async Task GetSpecialties_SlugsAreUnique()
    {
        var result = await _sut.GetSpecialties();

        var duplicates = result.Items
            .GroupBy(x => x.Slug, StringComparer.OrdinalIgnoreCase)
            .Where(g => g.Count() > 1)
            .Select(g => g.Key)
            .ToList();

        Assert.Empty(duplicates);
    }

    [Fact]
    public async Task GetDisciplines_SlugsAreUnique()
    {
        var result = await _sut.GetDisciplines();

        var duplicates = result.Items
            .GroupBy(x => x.Slug, StringComparer.OrdinalIgnoreCase)
            .Where(g => g.Count() > 1)
            .Select(g => g.Key)
            .ToList();

        Assert.Empty(duplicates);
    }

    [Fact]
    public async Task GetStates_ReturnsEveryState_WithAbbreviationAndRegion()
    {
        var result = await _sut.GetStates();

        Assert.Equal(context.State.Count(), result.Items.Count);
        Assert.All(result.Items, x => Assert.Equal(2, x.Abbr.Length));
        Assert.All(result.Items, x => Assert.NotEqual(Guid.Empty, x.RegionId));
    }

    [Fact]
    public async Task GetRegions_ReturnsEveryRegion()
    {
        var result = await _sut.GetRegions();

        Assert.Equal(context.Region.Count(), result.Items.Count);
        Assert.NotEmpty(result.Items);
    }

    [Fact]
    public async Task GetJobTypes_ReturnsEveryJobType()
    {
        var result = await _sut.GetJobTypes();

        Assert.Equal(context.JobType.Count(), result.Items.Count);
        Assert.NotEmpty(result.Items);
    }

    /// <summary>
    /// Demand weight is what makes the seeded catalog lopsided in the way a real board is, and
    /// what the website sorts "popular specialties" by. A zero or negative weight would drop a
    /// specialty out of the catalog entirely.
    /// </summary>
    [Fact]
    public async Task GetSpecialties_EveryDemandWeightIsPositive()
    {
        var result = await _sut.GetSpecialties();

        Assert.All(result.Items, x => Assert.True(x.DemandWeight > 0, $"{x.Name} has weight {x.DemandWeight}"));
    }
}
