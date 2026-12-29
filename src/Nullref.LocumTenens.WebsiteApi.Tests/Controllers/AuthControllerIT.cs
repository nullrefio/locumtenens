namespace Nullref.LocumTenens.WebsiteApi.Tests.Controllers;

/// <summary>
/// Sign-in for both account types, and the middleware chain that turns the resulting token into a
/// caller identity the service layer can read.
/// </summary>
/// <remarks>
/// The token carries exactly one role claim. Everything downstream — <c>[Authorize(Roles = …)]</c>
/// on the actions, and <c>UserContextMiddleware</c> lifting the subject onto
/// <c>IUserContextService</c> — hangs off that, so these are the tests that decide whether the
/// whole authorization story works or merely compiles.
/// </remarks>
public class AuthControllerIT : IntegrationTestBase
{
    public AuthControllerIT(CustomWebApplicationFactory factory, ITestOutputHelper outputHelper)
        : base(factory, outputHelper) { }

    [Fact]
    public async Task ClinicianLogin_IssuesATokenWithTheClinicianRole()
    {
        var response = await _client.PostAsJsonAsync($"{BaseApiUrl}clinician/login", new
        {
            email = "clinician1@test.com",
            password = CustomWebApplicationFactory.SeededPassword,
        });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal("clinician", body.RootElement.GetProperty("role").GetString());
        Assert.False(string.IsNullOrWhiteSpace(body.RootElement.GetProperty("accessToken").GetString()));
    }

    [Fact]
    public async Task FacilityLogin_IssuesATokenWithTheFacilityRole()
    {
        var response = await _client.PostAsJsonAsync($"{BaseApiUrl}facility-user/login", new
        {
            email = "facility1@test.com",
            password = CustomWebApplicationFactory.SeededPassword,
        });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal("facility", body.RootElement.GetProperty("role").GetString());
    }

    [Fact]
    public async Task Login_Is401ForAWrongPassword()
    {
        var response = await _client.PostAsJsonAsync($"{BaseApiUrl}clinician/login", new
        {
            email = "clinician1@test.com",
            password = "not-the-password",
        });

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Login_Is400ForAMalformedEmail()
    {
        var response = await _client.PostAsJsonAsync($"{BaseApiUrl}clinician/login", new
        {
            email = "not-an-email",
            password = CustomWebApplicationFactory.SeededPassword,
        });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    /// <summary>
    /// The two account types do not share a login. A clinician's credentials must not open a
    /// facility session, whatever the password.
    /// </summary>
    [Fact]
    public async Task FacilityLogin_RejectsAClinicianAddress()
    {
        var response = await _client.PostAsJsonAsync($"{BaseApiUrl}facility-user/login", new
        {
            email = "clinician1@test.com",
            password = CustomWebApplicationFactory.SeededPassword,
        });

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    /// <summary>
    /// The point of the whole chain: the profile the token opens is the account that logged in.
    /// If <c>UserContextMiddleware</c> failed to land the subject claim, this returns someone
    /// else's profile or a 404 — both of which have been shipped by other boards.
    /// </summary>
    [Fact]
    public async Task ProfileReflectsTheAccountThatSignedIn()
    {
        var email = await RegisterAndSignInAsClinician();

        using var body = JsonDocument.Parse(await _client.GetStringAsync($"{BaseApiUrl}clinician/profile"));

        Assert.Equal(email, body.RootElement.GetProperty("email").GetString());
    }

    [Fact]
    public async Task Profile_Is401WithNoToken()
    {
        SignOut();

        var response = await _client.GetAsync($"{BaseApiUrl}clinician/profile");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Profile_Is401WithAGarbageToken()
    {
        _client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", "not.a.jwt");

        var response = await _client.GetAsync($"{BaseApiUrl}clinician/profile");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    /// <summary>
    /// A token signed with a different key must not be accepted — the check that
    /// <c>ValidateIssuerSigningKey</c> is genuinely on.
    /// </summary>
    [Fact]
    public async Task Profile_Is401WithATokenSignedByAnotherKey()
    {
        var forged = new Nullref.LocumTenens.DataStorage.Services.Core.Features.Auth.Services.TokenService(
            new Nullref.LocumTenens.Infrastructure.JwtSettings
            {
                Issuer = CustomWebApplicationFactory.TestIssuer,
                Audience = CustomWebApplicationFactory.TestAudience,
                SigningKey = "a-completely-different-key-that-the-api-does-not-know-01234567",
                ExpirationDays = 1,
            });

        var (accessToken, _) = forged.Create(Guid.NewGuid(), "forged@test.example", "clinician");
        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);

        var response = await _client.GetAsync($"{BaseApiUrl}clinician/profile");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }
}
