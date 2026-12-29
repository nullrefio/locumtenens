namespace Nullref.LocumTenens.WebsiteApi.Tests.Controllers;

/// <summary>
/// Base class for controller integration tests: one <see cref="CustomWebApplicationFactory"/> —
/// and therefore one seeded in-memory database — per concrete test class, shared across that
/// class's cases via <see cref="IClassFixture{TFixture}"/>.
/// </summary>
/// <remarks>
/// Signing in goes through the real login endpoint rather than by minting a token in the test.
/// A hand-made token would prove the middleware parses tokens; logging in proves the whole chain
/// — the login action, the token it issues, the bearer scheme, and the claim the middleware lifts
/// onto <c>IUserContextService</c> — which is where the interesting mistakes live.
/// </remarks>
public abstract class IntegrationTestBase : IClassFixture<CustomWebApplicationFactory>
{
    protected const string BaseApiUrl = "api/v1/";

    protected static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
    };

    protected readonly CustomWebApplicationFactory _factory;
    protected readonly HttpClient _client;
    protected readonly ITestOutputHelper _outputHelper;

    protected IntegrationTestBase(CustomWebApplicationFactory factory, ITestOutputHelper outputHelper)
    {
        _factory = factory;
        _outputHelper = outputHelper;
        _client = factory.CreateClient();
    }

    /// <summary>
    /// Signs in as one of the seeded clinicians (<c>clinician1@test.com</c> … ) and attaches the
    /// bearer token to <see cref="_client"/> for the rest of the test.
    /// </summary>
    protected Task SignInAsClinician(int index = 1)
        => SignIn($"{BaseApiUrl}clinician/login", $"clinician{index}@test.com");

    /// <summary>
    /// Signs in as one of the seeded facility users (<c>facility1@test.com</c> … ).
    /// </summary>
    protected Task SignInAsFacility(int index = 1)
        => SignIn($"{BaseApiUrl}facility-user/login", $"facility{index}@test.com");

    /// <summary>Drops the bearer token, leaving the client anonymous.</summary>
    protected void SignOut() => _client.DefaultRequestHeaders.Authorization = null;

    /// <summary>
    /// Signs back in to an account created with <see cref="RegisterAndSignInAsClinician"/> or
    /// <see cref="RegisterAndSignInAsFacility"/>, both of which use <see cref="CustomWebApplicationFactory.SeededPassword"/>.
    /// </summary>
    protected Task SignInAs(string loginUrl, string email) => SignIn(loginUrl, email);

    /// <summary>
    /// Registers a brand-new clinician with a unique email and attaches the bearer token it
    /// returns to <see cref="_client"/>. <c>smallTest</c> seeding gives every class exactly one
    /// clinician (<c>clinician1@test.com</c>), so a test that needs an account of its own — or
    /// several distinct ones in the same test — has to make them, rather than assume an indexed
    /// seeded row exists.
    /// </summary>
    /// <returns>The email the new account was registered with.</returns>
    protected async Task<string> RegisterAndSignInAsClinician()
    {
        var email = $"clinician-{Guid.NewGuid():N}@test.com";

        var response = await _client.PostAsJsonAsync($"{BaseApiUrl}clinician/register", new
        {
            firstName = "Test",
            lastName = "Clinician",
            email,
            password = CustomWebApplicationFactory.SeededPassword,
        });

        if (!response.IsSuccessStatusCode)
        {
            var body = await response.Content.ReadAsStringAsync();
            throw new InvalidOperationException(
                $"Could not register clinician {email} ({(int)response.StatusCode}): {body}");
        }

        var token = await response.Content.ReadFromJsonAsync<TokenResponse>(JsonOptions);
        Assert.False(string.IsNullOrWhiteSpace(token?.AccessToken));

        _client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", token!.AccessToken);

        return email;
    }

    /// <summary>
    /// Registers a brand-new facility (and its first user) with a unique name/email and attaches
    /// the bearer token it returns to <see cref="_client"/>. See
    /// <see cref="RegisterAndSignInAsClinician"/> for why this exists.
    /// </summary>
    /// <returns>The email the new facility user was registered with.</returns>
    protected async Task<string> RegisterAndSignInAsFacility()
    {
        var suffix = Guid.NewGuid().ToString("N");
        var email = $"facility-{suffix}@test.com";

        using var states = JsonDocument.Parse(await _client.GetStringAsync($"{BaseApiUrl}data/state"));
        var stateId = states.RootElement.GetProperty("items")[0].GetProperty("id").GetGuid();

        var response = await _client.PostAsJsonAsync($"{BaseApiUrl}facility-user/register", new
        {
            firstName = "Test",
            lastName = "Facility User",
            email,
            password = CustomWebApplicationFactory.SeededPassword,
            facilityName = $"Test Facility {suffix}",
            facilityCity = "Testville",
            facilityStateId = stateId,
        });

        if (!response.IsSuccessStatusCode)
        {
            var body = await response.Content.ReadAsStringAsync();
            throw new InvalidOperationException(
                $"Could not register facility user {email} ({(int)response.StatusCode}): {body}");
        }

        var token = await response.Content.ReadFromJsonAsync<TokenResponse>(JsonOptions);
        Assert.False(string.IsNullOrWhiteSpace(token?.AccessToken));

        _client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", token!.AccessToken);

        return email;
    }

    /// <summary>
    /// Posts a job as whichever facility user is currently signed in, and returns its id. Reads
    /// the taxonomy anonymously first, which works under either account type since <c>data/*</c>
    /// is <c>[AllowAnonymous]</c> and does not disturb the caller's own bearer token.
    /// </summary>
    protected async Task<Guid> PostJobAsSignedInFacility()
    {
        using var specialties = JsonDocument.Parse(await _client.GetStringAsync($"{BaseApiUrl}data/specialty"));
        using var jobTypes = JsonDocument.Parse(await _client.GetStringAsync($"{BaseApiUrl}data/job-type"));
        using var states = JsonDocument.Parse(await _client.GetStringAsync($"{BaseApiUrl}data/state"));

        var specialty = specialties.RootElement.GetProperty("items")[0];

        var response = await _client.PostAsJsonAsync($"{BaseApiUrl}jobs", new
        {
            title = $"Integration test posting {Guid.NewGuid():N}",
            disciplineId = specialty.GetProperty("disciplineId").GetGuid(),
            specialtyId = specialty.GetProperty("id").GetGuid(),
            jobTypeId = jobTypes.RootElement.GetProperty("items")[0].GetProperty("id").GetGuid(),
            stateId = states.RootElement.GetProperty("items")[0].GetProperty("id").GetGuid(),
            city = "Testville",
            startDate = DateTime.UtcNow.AddDays(45).ToString("yyyy-MM-dd"),
            durationWeeks = 13,
            compUnit = "Hour",
            compValue = 210,
            compValueMax = 260,
            // Published, so the public search sees it; a new posting is a Draft otherwise.
            publishImmediately = true,
        });

        if (!response.IsSuccessStatusCode)
        {
            var body = await response.Content.ReadAsStringAsync();
            throw new InvalidOperationException(
                $"Could not post a job ({(int)response.StatusCode}): {body}");
        }

        using var created = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        return created.RootElement.GetProperty("jobId").GetGuid();
    }

    /// <summary>
    /// Applies as whichever clinician is currently signed in, which is also what synthesizes the
    /// <c>JobApplication</c> row and the message <c>Conversation</c> a facility-side test needs to
    /// find something to read. <c>smallTest</c> seeding carries no pre-built activity layer.
    /// </summary>
    protected async Task ApplyAsSignedInClinician(Guid jobId, string text = "I would like to apply for this position.")
    {
        var response = await _client.PostAsJsonAsync($"{BaseApiUrl}clinician/jobs/{jobId}/apply", new { text });

        if (!response.IsSuccessStatusCode)
        {
            var body = await response.Content.ReadAsStringAsync();
            throw new InvalidOperationException(
                $"Could not apply to job {jobId} ({(int)response.StatusCode}): {body}");
        }
    }

    private async Task SignIn(string loginUrl, string email)
    {
        var response = await _client.PostAsJsonAsync(loginUrl, new
        {
            email,
            password = CustomWebApplicationFactory.SeededPassword,
        });

        // A failure here is a broken fixture, not a failing assertion in the test that called it —
        // say so plainly rather than letting the caller fail on a null token twenty lines later.
        if (!response.IsSuccessStatusCode)
        {
            var body = await response.Content.ReadAsStringAsync();
            throw new InvalidOperationException(
                $"Could not sign in as {email} ({(int)response.StatusCode}): {body}");
        }

        var token = await response.Content.ReadFromJsonAsync<TokenResponse>(JsonOptions);
        Assert.False(string.IsNullOrWhiteSpace(token?.AccessToken));

        _client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", token!.AccessToken);
    }

    /// <summary>
    /// The login payload, read structurally rather than through the service-layer model, so the
    /// tests fail if the wire contract the website depends on changes shape.
    /// </summary>
    protected sealed class TokenResponse
    {
        public string? AccessToken { get; set; }
        public DateTime ExpiresAtUtc { get; set; }
    }

    /// <summary>A page of results, in the shape the website's <c>Paged&lt;T&gt;</c> expects.</summary>
    protected sealed class PagedResponse<T>
    {
        public List<T> Items { get; set; } = [];
        public int PageNumber { get; set; }
        public int PageSize { get; set; }
        public int TotalItems { get; set; }
        public int TotalPages { get; set; }
    }

    /// <summary>An unpaged list, in the shape the website expects.</summary>
    protected sealed class ListResponse<T>
    {
        public List<T> Items { get; set; } = [];
    }
}
