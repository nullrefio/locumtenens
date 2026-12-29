namespace Nullref.LocumTenens.Integrations.Hirehub.Tests.Services;

public class HirehubConnectionServiceTests : HirehubTestBase
{
    private readonly SecretProtector _protector = new("a-signing-key-that-is-long-enough-for-tests-0123456789");
    private readonly Mock<IHirehubClientFactory> _factory = new();
    private readonly Mock<IPingClient> _ping = new();

    public HirehubConnectionServiceTests()
    {
        client.Setup(x => x.Ping).Returns(_ping.Object);
        _factory.Setup(x => x.Create()).Returns(client.Object);
        // Start as an install with nothing configured, like production before a site admin saves a token.
        settings.Enabled = false;
        settings.ApiToken = string.Empty;
    }

    private HirehubConnectionService NewService() => new(NullLoggerFactory.Instance, context, settings, _protector, _factory.Object);

    [Fact]
    public async Task Save_StoresTheTokenEncrypted_AndTurnsTheIntegrationOn()
    {
        // Act
        var status = await NewService().Save("hh_live_abcdef123456", true, Guid.NewGuid());

        // Assert
        var row = context.HirehubConnection.AsNoTracking().Single();
        Assert.NotNull(row.EncryptedApiToken);
        Assert.DoesNotContain("abcdef", row.EncryptedApiToken);
        Assert.Equal("3456", row.TokenHint);
        Assert.Equal(HirehubTokenSourceConstants.Stored, status.TokenSource);
        Assert.Equal("3456", status.TokenHint);
        Assert.True(status.IsConfigured);
        Assert.True(settings.IsConfigured);
        Assert.Equal("hh_live_abcdef123456", settings.ApiToken);
    }

    [Fact]
    public async Task Save_StatusNeverContainsTheToken()
    {
        // Act
        var status = await NewService().Save("hh_live_abcdef123456", true, null);

        // Assert
        var json = System.Text.Json.JsonSerializer.Serialize(status);
        Assert.DoesNotContain("abcdef", json);
    }

    [Theory]
    [InlineData("short")]
    [InlineData("has a space in it 12345")]
    [InlineData("tab\tseparated12345")]
    public async Task Save_ImplausibleToken_IsRejectedAndNothingIsStored(string token)
    {
        // Act / Assert
        await Assert.ThrowsAnyAsync<Exception>(() => NewService().Save(token, true, null));
        Assert.Empty(context.HirehubConnection);
    }

    [Fact]
    public async Task Save_NoTokenAnywhere_IsRejected()
        => await Assert.ThrowsAnyAsync<Exception>(() => NewService().Save(null, true, null));

    [Fact]
    public async Task Save_WithoutAToken_ChangesOnlyTheSwitch_AndKeepsTheSavedToken()
    {
        // Arrange
        var service = NewService();
        await service.Save("hh_live_abcdef123456", true, null);

        // Act
        var status = await service.Save(null, false, null);

        // Assert
        Assert.False(status.IsEnabled);
        Assert.False(status.IsConfigured);
        Assert.Equal(HirehubTokenSourceConstants.Stored, status.TokenSource);
        Assert.Equal("3456", status.TokenHint);
    }

    [Fact]
    public async Task Load_ReadsAStoredTokenIntoTheSettings_ForAFreshInstance()
    {
        // Arrange
        await NewService().Save("hh_live_abcdef123456", true, null);
        settings.ApplyStored(null, true);
        settings.ApiToken = string.Empty;

        // Act
        await NewService().Load();

        // Assert
        Assert.Equal("hh_live_abcdef123456", settings.ApiToken);
        Assert.True(settings.IsConfigured);
    }

    [Fact]
    public async Task Load_TokenFromAnotherKey_LeavesTheIntegrationOffInsteadOfThrowing()
    {
        // Arrange
        context.HirehubConnection.Add(new DbEntity.HirehubConnection
        {
            EncryptedApiToken = new SecretProtector("a-different-key-entirely-0123456789-abcdef").Protect("hh_live_abcdef123456"),
            TokenHint = "3456",
            IsEnabled = true,
        });
        context.SaveChanges();
        context.ChangeTracker.Clear();

        // Act
        var status = await NewService().GetStatus();

        // Assert
        Assert.Equal(HirehubTokenSourceConstants.None, status.TokenSource);
        Assert.False(status.IsConfigured);
    }

    [Fact]
    public async Task RemoveToken_ForgetsIt_AndDisablesSync()
    {
        // Arrange
        var service = NewService();
        await service.Save("hh_live_abcdef123456", true, null);

        // Act
        var status = await service.RemoveToken();

        // Assert
        Assert.Equal(HirehubTokenSourceConstants.None, status.TokenSource);
        Assert.False(status.IsConfigured);
        Assert.Null(context.HirehubConnection.AsNoTracking().Single().EncryptedApiToken);
    }

    [Fact]
    public async Task Test_NoToken_FailsWithoutCallingHireHub()
    {
        // Act
        var result = await NewService().Test();

        // Assert
        Assert.False(result.Succeeded);
        _ping.Verify(x => x.PingAsync(It.IsAny<string>()), Times.Never);
    }

    [Fact]
    public async Task Test_ValidToken_ReturnsTheClientName()
    {
        // Arrange
        var service = NewService();
        await service.Save("hh_live_abcdef123456", true, null);
        _ping.Setup(x => x.PingAsync(It.IsAny<string>()))
            .ReturnsAsync(new PingModel { ClientName = "Locum Tenens Partners", ClientSlug = "jtp", TokenName = "website" });

        // Act
        var result = await service.Test();

        // Assert
        Assert.True(result.Succeeded);
        Assert.Equal("Locum Tenens Partners", result.ClientName);
    }

    [Fact]
    public async Task Test_Rejected_ReturnsTheReasonInsteadOfThrowing()
    {
        // Arrange
        var service = NewService();
        await service.Save("hh_live_abcdef123456", true, null);
        _ping.Setup(x => x.PingAsync(It.IsAny<string>())).ThrowsAsync(Problem(403, "token_not_bound_to_client", "This token is not bound."));

        // Act
        var result = await service.Test();

        // Assert
        Assert.False(result.Succeeded);
        Assert.Equal("token_not_bound_to_client", result.Code);
        Assert.Equal("This token is not bound.", result.Message);
    }

    [Fact]
    public async Task Test_Unreachable_ReturnsTheReasonInsteadOfThrowing()
    {
        // Arrange
        var service = NewService();
        await service.Save("hh_live_abcdef123456", true, null);
        _ping.Setup(x => x.PingAsync(It.IsAny<string>())).ThrowsAsync(new HttpRequestException("no route"));

        // Act
        var result = await service.Test();

        // Assert
        Assert.False(result.Succeeded);
        Assert.Contains("no route", result.Message);
    }
}
