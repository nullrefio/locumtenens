using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Nullref.LocumTenens.DataStorage;
using DbEntity = Nullref.LocumTenens.DataStorage.Entity;

namespace Nullref.LocumTenens.WebsiteApi.Tests.Controllers;

/// <summary>
/// The License Planner over HTTP: three anonymous reads (the public tool needs no account), and
/// <c>licensing/mine</c> for a signed-in clinician. What this layer adds over the service tests is
/// the role gate, the model binding, the status codes and the shape of the JSON.
/// </summary>
/// <remarks>
/// The compact and requirement rows these tests read are seeded by the tests themselves, through
/// the host's own <see cref="DataContext"/>, under codes prefixed <c>IT-</c>. That keeps the class
/// independent of whatever licensing data <c>MockDataSeeder</c> loads from CSV; only the taxonomy
/// (disciplines, states) and the seeded clinician are assumed.
/// </remarks>
public class LicensePlannerControllerIT : IntegrationTestBase
{
    private const string Licensing = BaseApiUrl + "licensing/";

    /// <summary>Property names that would mean a clinician's own data leaked into a public read.</summary>
    private static readonly string[] ClinicianDataKeys =
    [
        "clinicianId", "email", "firstName", "lastName", "passwordHash", "phone",
        "licenseNumber", "licensedStateAbbrs", "verifiedTimestamp",
    ];

    public LicensePlannerControllerIT(CustomWebApplicationFactory factory, ITestOutputHelper outputHelper)
        : base(factory, outputHelper) { }

    // --------------------------------------------------------------------------------- evaluate

    [Fact]
    public async Task Evaluate_WorksAnonymously()
    {
        // Arrange
        SignOut();
        var discipline = await FirstDisciplineSlug();

        // Act
        var response = await _client.PostAsJsonAsync($"{Licensing}evaluate", new
        {
            disciplineSlug = discipline,
            heldStateAbbrs = new[] { "TX" },
            homeStateAbbr = "TX",
        });

        // Assert
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal(discipline, body.RootElement.GetProperty("disciplineSlug").GetString());
        var results = body.RootElement.GetProperty("results");
        Assert.True(results.GetArrayLength() > 1);
        var texas = results.EnumerateArray().Single(x => x.GetProperty("stateAbbr").GetString() == "TX");
        Assert.Equal("AlreadyLicensed", texas.GetProperty("path").GetString());
    }

    [Fact]
    public async Task Evaluate_WithACompactSeeded_ReportsTheRouteAsAName()
    {
        // Arrange
        SignOut();
        var seeded = await EnsureReferenceData();

        // Act
        var response = await _client.PostAsJsonAsync($"{Licensing}evaluate", new
        {
            disciplineSlug = seeded.DisciplineSlug,
            heldStateAbbrs = new[] { "TX" },
            homeStateAbbr = "TX",
        });

        // Assert
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var florida = body.RootElement.GetProperty("results").EnumerateArray()
            .Single(x => x.GetProperty("stateAbbr").GetString() == "FL");
        Assert.Equal("CoveredByMultistate", florida.GetProperty("path").GetString());
        Assert.Equal("IT-NLC", florida.GetProperty("compactCode").GetString());
    }

    [Fact]
    public async Task Evaluate_Is400ForABodyWithNoCredential()
    {
        SignOut();

        var response = await _client.PostAsJsonAsync($"{Licensing}evaluate", new { heldStateAbbrs = new[] { "TX" } });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Evaluate_Is404ForAnUnknownCredential()
    {
        SignOut();

        var response = await _client.PostAsJsonAsync($"{Licensing}evaluate", new
        {
            disciplineSlug = "no-such-credential",
            heldStateAbbrs = Array.Empty<string>(),
        });

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact(Skip = "Gap: the shared CustomWebApplicationFactory pins RateLimiting to Development limits "
        + "(LicensingEvaluatePermitLimit 2000), so the named licensing-evaluate policy cannot trip. A test needs its "
        + "own factory with RateLimiting:LicensingEvaluatePermitLimit = 2, and a second host in one class has not "
        + "been tried against the Serilog 'logger is already frozen' boot race. Expected: the third POST is 429.")]
    public Task Evaluate_IsRateLimited_ByTheNamedPolicy()
        => Task.CompletedTask;

    // ----------------------------------------------------------------------- compact, requirement

    [Fact]
    public async Task Compact_IsAnonymouslyReadable_AndFiltersByCredential()
    {
        // Arrange
        SignOut();
        var seeded = await EnsureReferenceData();

        // Act
        var all = await _client.GetAsync($"{Licensing}compact");
        var filtered = await _client.GetAsync($"{Licensing}compact?disciplineSlug={seeded.DisciplineSlug}");
        var unrelated = await _client.GetAsync($"{Licensing}compact?disciplineSlug=no-such-credential");

        // Assert
        Assert.Equal(HttpStatusCode.OK, all.StatusCode);
        Assert.Contains("IT-NLC", await CodesOf(all));
        Assert.Equal(HttpStatusCode.OK, filtered.StatusCode);
        Assert.Contains("IT-NLC", await CodesOf(filtered));
        Assert.Equal(HttpStatusCode.OK, unrelated.StatusCode);
        Assert.DoesNotContain("IT-NLC", await CodesOf(unrelated));
    }

    [Fact]
    public async Task Requirement_IsAnonymouslyReadable()
    {
        // Arrange
        SignOut();
        var seeded = await EnsureReferenceData();

        // Act
        var response = await _client.GetAsync(
            $"{Licensing}requirement?disciplineSlug={seeded.DisciplineSlug}&stateSlug={seeded.StateSlug}");

        // Assert
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal("Florida IT Board", body.RootElement.GetProperty("boardName").GetString());
        Assert.Equal(110m, body.RootElement.GetProperty("applicationFeeUsd").GetDecimal());
        Assert.Contains(body.RootElement.GetProperty("compactRoutes").EnumerateArray(),
            x => x.GetProperty("code").GetString() == "IT-NLC");
    }

    [Fact]
    public async Task Requirement_Is404ForAStateWithNoRow()
    {
        SignOut();
        var discipline = await FirstDisciplineSlug();

        var response = await _client.GetAsync($"{Licensing}requirement?disciplineSlug={discipline}&stateSlug=no-such-state");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task Requirement_Is400WhenTheStateIsMissing()
    {
        SignOut();
        var discipline = await FirstDisciplineSlug();

        var response = await _client.GetAsync($"{Licensing}requirement?disciplineSlug={discipline}");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    // ------------------------------------------------------------------------------------- mine

    [Fact]
    public async Task Mine_Is401ForAnAnonymousCaller()
    {
        SignOut();

        var response = await _client.GetAsync($"{Licensing}mine");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Mine_Is403ForAFacilityUser()
    {
        await SignInAsFacility();

        var response = await _client.GetAsync($"{Licensing}mine");

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task Mine_WorksForASignedInClinician()
    {
        // Arrange
        await SignInAsClinician();
        var discipline = await FirstDisciplineSlug();

        // Act
        var response = await _client.GetAsync($"{Licensing}mine?disciplineSlug={discipline}");

        // Assert
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal(discipline, body.RootElement.GetProperty("disciplineSlug").GetString());
        Assert.True(body.RootElement.GetProperty("results").GetArrayLength() > 1);
    }

    [Fact]
    public async Task Mine_Is422WhenNoCredentialIsGivenAndTheProfileHasNone()
    {
        // Arrange: a brand-new account has no discipline on its profile.
        await RegisterAndSignInAsClinician();

        // Act
        var response = await _client.GetAsync($"{Licensing}mine");

        // Assert
        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
    }

    // ----------------------------------------------------------------- no clinician data in public

    /// <summary>
    /// The three public reads describe the world (compacts, boards, routes), never a person. Even
    /// when the caller happens to carry a clinician's token, nothing about that clinician may
    /// appear in them.
    /// </summary>
    [Fact]
    public async Task PublicEndpoints_NeverReturnClinicianData()
    {
        // Arrange
        var seeded = await EnsureReferenceData();
        await SignInAsClinician();

        // Act
        var bodies = new[]
        {
            await _client.GetStringAsync($"{Licensing}compact"),
            await _client.GetStringAsync($"{Licensing}requirement?disciplineSlug={seeded.DisciplineSlug}&stateSlug={seeded.StateSlug}"),
            await PostEvaluate(seeded.DisciplineSlug),
        };

        // Assert
        foreach (var json in bodies)
        {
            using var document = JsonDocument.Parse(json);
            var keys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            CollectKeys(document.RootElement, keys);

            Assert.Empty(keys.Intersect(ClinicianDataKeys, StringComparer.OrdinalIgnoreCase));
            Assert.DoesNotContain("clinician1@test.com", json);
        }
    }

    [Fact]
    public async Task Evaluate_ReturnsOnlyThePlannersOwnFields()
    {
        // Arrange
        SignOut();
        var discipline = await FirstDisciplineSlug();
        string[] allowed = ["disciplineSlug", "disciplineName", "homeStateAbbr", "results"];

        // Act
        using var body = JsonDocument.Parse(await PostEvaluate(discipline));

        // Assert
        var unexpected = body.RootElement.EnumerateObject().Select(x => x.Name)
            .Except(allowed, StringComparer.OrdinalIgnoreCase);
        Assert.Empty(unexpected);
    }

    // --------------------------------------------------------------------------------- helpers

    private sealed record SeededReference(string DisciplineSlug, string StateSlug);

    private async Task<string> FirstDisciplineSlug()
    {
        using var disciplines = JsonDocument.Parse(await _client.GetStringAsync($"{BaseApiUrl}data/discipline"));
        return disciplines.RootElement.GetProperty("items")[0].GetProperty("slug").GetString()!;
    }

    private async Task<string> PostEvaluate(string disciplineSlug)
    {
        var response = await _client.PostAsJsonAsync($"{Licensing}evaluate", new
        {
            disciplineSlug,
            heldStateAbbrs = new[] { "TX" },
            homeStateAbbr = "TX",
        });
        response.EnsureSuccessStatusCode();
        return await response.Content.ReadAsStringAsync();
    }

    private static async Task<List<string>> CodesOf(HttpResponseMessage response)
    {
        using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        return body.RootElement.GetProperty("items").EnumerateArray()
            .Select(x => x.GetProperty("code").GetString()!)
            .ToList();
    }

    private static void CollectKeys(JsonElement element, HashSet<string> keys)
    {
        switch (element.ValueKind)
        {
            case JsonValueKind.Object:
                foreach (var property in element.EnumerateObject())
                {
                    keys.Add(property.Name);
                    CollectKeys(property.Value, keys);
                }
                break;
            case JsonValueKind.Array:
                foreach (var item in element.EnumerateArray())
                    CollectKeys(item, keys);
                break;
        }
    }

    /// <summary>
    /// Adds, once per host, a multistate compact ("IT-NLC") covering the first discipline with
    /// Texas and Florida issuing, and a Florida requirement row for it, replacing any Florida row
    /// for that credential a seed may have loaded so the assertions are about this data.
    /// </summary>
    private async Task<SeededReference> EnsureReferenceData()
    {
        using var scope = _factory.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<DataContext>();

        var discipline = await context.Discipline.AsNoTracking().OrderBy(x => x.Name).FirstAsync();
        var states = await context.State.AsNoTracking().Where(x => x.Abbr == "TX" || x.Abbr == "FL").ToListAsync();
        var texas = states.Single(x => x.Abbr == "TX");
        var florida = states.Single(x => x.Abbr == "FL");

        if (!await context.LicensureCompact.AnyAsync(x => x.Code == "IT-NLC"))
        {
            var asOf = new DateTime(2026, 9, 1, 0, 0, 0, DateTimeKind.Utc);

            context.StateLicensingRequirement.RemoveRange(
                await context.StateLicensingRequirement
                    .Where(x => x.StateId == florida.Id && x.DisciplineId == discipline.Id)
                    .ToListAsync());

            context.LicensureCompact.Add(new DbEntity.LicensureCompact
            {
                Code = "IT-NLC",
                Name = "IT multistate compact",
                Kind = CompactKindConstants.MultistateLicense,
                OfficialUrl = "https://example.test/compact",
                SourceUrl = "https://example.test/compact-source",
                AsOfDate = asOf,
                DisciplineList = [new DbEntity.LicensureCompactDiscipline { DisciplineId = discipline.Id }],
                MemberList =
                [
                    new DbEntity.LicensureCompactMember
                    {
                        StateId = texas.Id, Status = CompactMemberStatusConstants.Issuing,
                        SourceUrl = "https://example.test/member", AsOfDate = asOf,
                    },
                    new DbEntity.LicensureCompactMember
                    {
                        StateId = florida.Id, Status = CompactMemberStatusConstants.Issuing,
                        SourceUrl = "https://example.test/member", AsOfDate = asOf,
                    },
                ],
            });

            context.StateLicensingRequirement.Add(new DbEntity.StateLicensingRequirement
            {
                StateId = florida.Id,
                DisciplineId = discipline.Id,
                BoardName = "Florida IT Board",
                BoardUrl = "https://example.test/board",
                ApplicationFeeUsd = 110m,
                SourceUrl = "https://example.test/requirement",
                AsOfDate = asOf,
            });

            await context.SaveChangesAsync();
        }

        return new SeededReference(discipline.Slug, florida.Slug);
    }
}
