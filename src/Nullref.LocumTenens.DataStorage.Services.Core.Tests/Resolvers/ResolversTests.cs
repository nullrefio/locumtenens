namespace Nullref.LocumTenens.DataStorage.Services.Core.Tests.Resolvers;

/// <summary>
/// The taxonomy resolvers, which are what turn a URL segment into a lookup row.
/// </summary>
/// <remarks>
/// Every SEO landing page on the site starts here: <c>/allergy-jobs/dnp/arkansas</c> is three
/// resolver calls before it is a query. A resolver that fails to match a segment does not error —
/// it returns null, and the page 404s. So the interesting tests are the ones about which spellings
/// of a segment are accepted.
/// </remarks>
public class ResolversTests : TestBase
{
    public ResolversTests(ITestOutputHelper outputHelper) : base(outputHelper) { }

    // ----------------------------------------------------------------------- nullable ids

    /// <summary>
    /// Regression: each resolver's <c>Resolve(Guid?)</c> once called itself (overload resolution
    /// preferred it over the inherited <c>Resolve(Guid)</c>) and overflowed the stack on any non-null
    /// id. A <c>Guid?</c> argument that happens to hold a value has to find the row.
    /// </summary>
    [Fact]
    public void EveryResolver_ANullableIdThatHoldsAValue_FindsTheRow()
    {
        var specialty = context.Specialty.AsNoTracking().First();
        var discipline = context.Discipline.AsNoTracking().First();
        var state = context.State.AsNoTracking().First();
        var region = context.Region.AsNoTracking().First();
        var jobType = context.JobType.AsNoTracking().First();

        Assert.Equal(specialty.Id, specialtyResolver.Resolve((Guid?)specialty.Id)?.Id);
        Assert.Equal(discipline.Id, disciplineResolver.Resolve((Guid?)discipline.Id)?.Id);
        Assert.Equal(state.Id, stateResolver.Resolve((Guid?)state.Id)?.Id);
        Assert.Equal(region.Id, regionResolver.Resolve((Guid?)region.Id)?.Id);
        Assert.Equal(jobType.Id, jobTypeResolver.Resolve((Guid?)jobType.Id)?.Id);
    }

    // -------------------------------------------------------------------------------- specialty

    [Fact]
    public void SpecialtyResolver_ResolvesById()
    {
        var specialty = context.Specialty.AsNoTracking().First();

        Assert.Equal(specialty.Id, specialtyResolver.Resolve(specialty.Id)?.Id);
    }

    [Fact]
    public void SpecialtyResolver_ResolvesANullIdToNull()
    {
        Assert.Null(specialtyResolver.Resolve((Guid?)null));
    }

    [Fact]
    public void SpecialtyResolver_ResolvesTheStoredSlug()
    {
        var specialty = context.Specialty.AsNoTracking().First();

        Assert.Equal(specialty.Id, specialtyResolver.Resolve(specialty.Slug)?.Id);
    }

    /// <summary>
    /// The public URL carries a <c>-jobs</c> suffix that the stored slug does not, so
    /// <c>/allergy-jobs</c> has to resolve against <c>allergy</c>.
    /// </summary>
    [Fact]
    public void SpecialtyResolver_ResolvesThePublicJobsSuffixedSlug()
    {
        var specialty = context.Specialty.AsNoTracking().First();

        Assert.Equal(specialty.Id, specialtyResolver.Resolve(specialty.Slug.WithJobsSuffix())?.Id);
    }

    [Fact]
    public void SpecialtyResolver_ReturnsNullForAnUnknownSlug()
    {
        Assert.Null(specialtyResolver.Resolve("not-a-specialty"));
    }

    [Fact]
    public void SpecialtyResolver_All_CoversTheTable()
    {
        Assert.Equal(context.Specialty.Count(), specialtyResolver.All.Count);
    }

    // ------------------------------------------------------------------------------- discipline

    [Fact]
    public void DisciplineResolver_ResolvesTheStoredSlug()
    {
        var discipline = context.Discipline.AsNoTracking().First();

        Assert.Equal(discipline.Id, disciplineResolver.Resolve(discipline.Slug)?.Id);
    }

    /// <summary>
    /// A job detail URL carries the credential as its second segment — <c>/allergy-jobs/dnp/…</c>
    /// — which is the code, not the slug. Both have to resolve or half the indexed URLs 404.
    /// </summary>
    [Fact]
    public void DisciplineResolver_FallsBackToTheCredentialCode()
    {
        var discipline = context.Discipline.AsNoTracking().First();

        Assert.Equal(discipline.Id, disciplineResolver.ResolveByCode(discipline.Code)?.Id);
        Assert.Equal(discipline.Id, disciplineResolver.Resolve(discipline.Code)?.Id);
    }

    [Fact]
    public void DisciplineResolver_IsCaseInsensitiveOnTheCode()
    {
        var discipline = context.Discipline.AsNoTracking().First();

        Assert.Equal(discipline.Id, disciplineResolver.Resolve(discipline.Code.ToLowerInvariant())?.Id);
        Assert.Equal(discipline.Id, disciplineResolver.Resolve(discipline.Code.ToUpperInvariant())?.Id);
    }

    [Fact]
    public void DisciplineResolver_ReturnsNullForAnUnknownSegment()
    {
        Assert.Null(disciplineResolver.Resolve("not-a-credential"));
    }

    // ------------------------------------------------------------------------------------ state

    /// <summary>
    /// The landing-page routes pass a slug (<c>arkansas</c>); the search filter passes an
    /// abbreviation (<c>AR</c>). One resolver takes both.
    /// </summary>
    [Fact]
    public void StateResolver_ResolvesSlugAndAbbreviation()
    {
        var state = context.State.AsNoTracking().First();

        Assert.Equal(state.Id, stateResolver.Resolve(state.Slug)?.Id);
        Assert.Equal(state.Id, stateResolver.Resolve(state.Abbr)?.Id);
        Assert.Equal(state.Id, stateResolver.Resolve(state.Abbr.ToLowerInvariant())?.Id);
    }

    [Fact]
    public void StateResolver_ReturnsNullForBlankAndUnknownSegments()
    {
        Assert.Null(stateResolver.Resolve(string.Empty));
        Assert.Null(stateResolver.Resolve("   "));
        Assert.Null(stateResolver.Resolve("not-a-state"));
    }

    [Fact]
    public void StateResolver_CarriesTheRegion()
    {
        var state = context.State.AsNoTracking().First();

        Assert.NotNull(stateResolver.Resolve(state.Id)?.Region);
    }

    // -------------------------------------------------------------------------- region/job type

    [Fact]
    public void RegionResolver_All_CoversTheTable()
    {
        Assert.Equal(context.Region.Count(), regionResolver.All.Count);
    }

    [Fact]
    public void JobTypeResolver_All_CoversTheTable()
    {
        Assert.Equal(context.JobType.Count(), jobTypeResolver.All.Count);
    }

    /// <summary>
    /// A resolver is a per-request memo. Two calls must give the same answer, and the second must
    /// not go back to the database — the whole reason they exist is that a landing page would
    /// otherwise read the taxonomy four times per request.
    /// </summary>
    [Fact]
    public void Resolvers_AreStableAcrossCalls()
    {
        var specialty = context.Specialty.AsNoTracking().First();

        var first = specialtyResolver.Resolve(specialty.Slug);
        var second = specialtyResolver.Resolve(specialty.Slug);

        Assert.Same(first, second);
    }
}
