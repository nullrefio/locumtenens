using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using Nullref.LocumTenens.DataStorage.Services.Core.Features.Auth.Services;

namespace Nullref.LocumTenens.DataStorage.Services.Core.Tests.Infrastructure;

/// <summary>
/// The Infrastructure helpers, which have no database and no DI and so need no fixture.
/// </summary>
/// <remarks>
/// These are small, but three of them are load-bearing across project boundaries:
/// <see cref="SeoSlug"/> has to agree with what the seeder wrote and what the website links to,
/// <see cref="JobReferenceIdGenerator"/> defines the last segment of every indexed job URL, and
/// <see cref="PasswordHasher"/> is the only thing standing between the demo and a plaintext
/// password column.
/// </remarks>
public class SeoSlugTests
{
    [Theory]
    [InlineData("Allergy", "allergy")]
    [InlineData("Allergy/Immunology", "allergy-immunology")]
    [InlineData("Obstetrics & Gynecology", "obstetrics-and-gynecology")]
    [InlineData("Family Practice", "family-practice")]
    [InlineData("Physician Assistant (Surgical)", "physician-assistant-surgical")]
    [InlineData("Ear, Nose & Throat", "ear-nose-and-throat")]
    [InlineData("  Leading and trailing  ", "leading-and-trailing")]
    public void From_ProducesTheExpectedSegment(string name, string expected)
    {
        Assert.Equal(expected, SeoSlug.From(name));
    }

    [Fact]
    public void From_NeverEmitsDoubleOrEdgeHyphens()
    {
        var slug = SeoSlug.From("--- Hospitalist //// Nocturnist ---");

        Assert.DoesNotContain("--", slug);
        Assert.False(slug.StartsWith('-'));
        Assert.False(slug.EndsWith('-'));
    }

    [Fact]
    public void From_ReturnsEmptyForBlankInput()
    {
        Assert.Equal(string.Empty, SeoSlug.From("   "));
    }

    /// <summary>
    /// The public URL carries the suffix; the stored column does not. Both directions have to be
    /// idempotent, because both are applied in places that cannot know whether it is already there.
    /// </summary>
    [Fact]
    public void JobsSuffix_RoundTrips_AndIsIdempotent()
    {
        Assert.Equal("allergy-jobs", "allergy".WithJobsSuffix());
        Assert.Equal("allergy-jobs", "allergy-jobs".WithJobsSuffix());
        Assert.Equal("allergy", "allergy-jobs".StripJobsSuffix());
        Assert.Equal("allergy", "allergy".StripJobsSuffix());
    }
}

public class JobReferenceIdGeneratorTests
{
    private const string Alphabet = "ABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789";

    /// <summary>
    /// Eight characters, always, drawn from <c>[A-Z0-9]</c>. The URL shape is public and indexed,
    /// and a shorter or differently-charactered id would be a visibly different one.
    /// </summary>
    [Fact]
    public void Generate_ProducesEightAlphanumericCharacters()
    {
        for (var i = 0; i < 200; i++)
        {
            var id = JobReferenceIdGenerator.Generate();
            Assert.Equal(8, id.Length);
            Assert.All(id, c => Assert.Contains(c, Alphabet));
        }
    }

    /// <summary>
    /// The boundaries of the caller-supplied uniform source. A generator that returns a value just
    /// under 1.0 must clamp to the alphabet's last symbol rather than index past it.
    /// </summary>
    [Theory]
    [InlineData(0.0, "AAAAAAAA")]
    [InlineData(0.9999999, "99999999")]
    public void Generate_ClampsToTheAlphabetRange(double sample, string expected)
    {
        Assert.Equal(expected, JobReferenceIdGenerator.Generate(() => sample));
    }

    /// <summary>
    /// A seeded generator has to give the same ids every time, or a reseeded demo database
    /// invalidates every URL anyone wrote down.
    /// </summary>
    [Fact]
    public void Generate_IsReproducibleForAGivenSource()
    {
        static Func<double> Source()
        {
            var random = new Random(12345);
            return random.NextDouble;
        }

        var first = Enumerable.Range(0, 20).Select(_ => JobReferenceIdGenerator.Generate(Source())).ToList();
        var second = Enumerable.Range(0, 20).Select(_ => JobReferenceIdGenerator.Generate(Source())).ToList();

        Assert.Equal(first, second);
    }

    [Theory]
    [InlineData("job-4K9QXTA2", "4K9QXTA2")]
    [InlineData("JOB-4K9QXTA2", "4K9QXTA2")]
    [InlineData("4K9QXTA2", "4K9QXTA2")]
    public void Normalize_StripsThePublicPrefix(string segment, string expected)
    {
        Assert.Equal(expected, JobReferenceIdGenerator.Normalize(segment));
    }
}

public class PasswordHasherTests
{
    [Fact]
    public void Hash_ThenVerify_RoundTrips()
    {
        var hash = PasswordHasher.Hash("Sup3rSecret!");

        Assert.True(PasswordHasher.Verify("Sup3rSecret!", hash));
        Assert.False(PasswordHasher.Verify("sup3rsecret!", hash));
        Assert.False(PasswordHasher.Verify("something else", hash));
    }

    /// <summary>
    /// Salted, so two accounts with the same password do not share a hash — which is what stops a
    /// leaked table from being sorted into "everyone who used the same password".
    /// </summary>
    [Fact]
    public void Hash_IsSalted()
    {
        Assert.NotEqual(PasswordHasher.Hash("same password"), PasswordHasher.Hash("same password"));
    }

    /// <summary>
    /// A malformed stored hash is a data problem, not a login attempt to crash on. Verify returns
    /// false rather than throwing, so one bad row cannot 500 the login endpoint.
    /// </summary>
    [Theory]
    [InlineData("")]
    [InlineData("not-a-hash")]
    [InlineData("210000.not-base64.also-not-base64")]
    [InlineData("notanumber.c2FsdA==.aGFzaA==")]
    public void Verify_ReturnsFalseForAMalformedHash(string storedHash)
    {
        Assert.False(PasswordHasher.Verify("anything", storedHash));
    }
}

public class PasswordPolicyTests
{
    [Theory]
    [InlineData("Sup3rSecret!")]
    [InlineData("abcdefghi1")]
    public void Validate_AcceptsACompliantPassword(string password)
    {
        Assert.Null(PasswordPolicy.Validate(password));
        Assert.True(PasswordPolicy.IsValid(password));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("short1")]
    [InlineData("alllettersnodigits")]
    [InlineData("1234567890")]
    public void Validate_RejectsAndExplains(string? password)
    {
        Assert.False(string.IsNullOrEmpty(PasswordPolicy.Validate(password)));
        Assert.False(PasswordPolicy.IsValid(password));
    }

    /// <summary>
    /// A maximum matters as much as a minimum: PBKDF2 hashes whatever it is handed, so an
    /// unbounded field is a cheap way to make every login attempt expensive.
    /// </summary>
    [Fact]
    public void Validate_RejectsAnUnboundedPassword()
    {
        Assert.NotNull(PasswordPolicy.Validate(new string('a', PasswordPolicy.MaximumLength) + "1"));
    }
}

public class TokenServiceTests
{
    private static readonly JwtSettings Settings = new()
    {
        Issuer = "locumtenens-tests",
        Audience = "locumtenens-tests",
        SigningKey = "locumtenens-unit-test-signing-key-not-a-secret-0123456789",
        ExpirationDays = 30,
    };

    /// <summary>
    /// The token carries exactly one role claim — the only discriminator between the two
    /// login-able account types — which the API maps straight onto
    /// <c>[Authorize(Roles = ...)]</c>.
    /// </summary>
    [Theory]
    [InlineData(TokenService.ClinicianRole)]
    [InlineData(TokenService.FacilityRole)]
    public void CreateToken_CarriesTheIdEmailAndRole(string role)
    {
        var userId = Guid.NewGuid();
        var sut = new TokenService(Settings);

        var (accessToken, expiresAtUtc) = sut.Create(userId, "someone@test.example", role);

        var token = new JwtSecurityTokenHandler().ReadJwtToken(accessToken);

        Assert.Equal(Settings.Issuer, token.Issuer);
        Assert.Contains(Settings.Audience, token.Audiences);
        Assert.Equal(userId.ToString(), token.Claims.Single(x => x.Type == ClaimTypes.NameIdentifier).Value);
        Assert.Equal(role, token.Claims.Single(x => x.Type == ClaimTypes.Role).Value);
        Assert.True(expiresAtUtc > DateTime.UtcNow);
    }

    /// <summary>
    /// The token carries no facility id and no permissions — every service re-derives those from
    /// the user id, so a stale token can never carry stale authority.
    /// </summary>
    [Fact]
    public void CreateToken_CarriesNoAuthorityBeyondTheRole()
    {
        var sut = new TokenService(Settings);

        var (accessToken, _) = sut.Create(Guid.NewGuid(), "someone@test.example", TokenService.FacilityRole);
        var token = new JwtSecurityTokenHandler().ReadJwtToken(accessToken);

        Assert.Single(token.Claims, x => x.Type == ClaimTypes.Role);
        Assert.DoesNotContain(token.Claims, x => x.Type.Contains("facility", StringComparison.OrdinalIgnoreCase));
        Assert.DoesNotContain(token.Claims, x => x.Type.Contains("permission", StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>
    /// Two tokens for the same account are distinct — the jti claim is fresh each time — so one
    /// cannot be mistaken for a replay of the other.
    /// </summary>
    [Fact]
    public void CreateToken_IssuesADistinctTokenEachTime()
    {
        var sut = new TokenService(Settings);
        var userId = Guid.NewGuid();

        var first = sut.Create(userId, "someone@test.example", TokenService.ClinicianRole).AccessToken;
        var second = sut.Create(userId, "someone@test.example", TokenService.ClinicianRole).AccessToken;

        Assert.NotEqual(first, second);
    }

    [Fact]
    public void CreateToken_FallsBackToThirtyDaysWhenExpirationIsUnset()
    {
        var sut = new TokenService(new JwtSettings
        {
            Issuer = Settings.Issuer,
            Audience = Settings.Audience,
            SigningKey = Settings.SigningKey,
            ExpirationDays = 0,
        });

        var (_, expiresAtUtc) = sut.Create(Guid.NewGuid(), "someone@test.example", TokenService.ClinicianRole);

        Assert.InRange(expiresAtUtc, DateTime.UtcNow.AddDays(29), DateTime.UtcNow.AddDays(31));
    }
}
