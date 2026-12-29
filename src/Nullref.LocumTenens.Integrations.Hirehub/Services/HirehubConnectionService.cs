using Nullref.Common.ModelBases.Exceptions;

namespace Nullref.LocumTenens.Integrations.Hirehub.Services;

public interface IHirehubConnectionService
{
    /// <summary>
    /// Reads the stored credentials and applies them to the live <see cref="HirehubSettings"/>, so a
    /// token saved on the Admin screen takes effect without a restart. Called at startup, before a
    /// sync, and by every method below; never throws.
    /// </summary>
    Task Load();

    Task<HirehubConnectionStatus> GetStatus();

    /// <summary>
    /// Stores <paramref name="apiToken"/> (encrypted) and the kill switch. Leave the token null to
    /// change only the switch and keep the saved token.
    /// </summary>
    Task<HirehubConnectionStatus> Save(string? apiToken, bool isEnabled, Guid? savedByFacilityUserId);

    /// <summary>Forgets the stored token. A token from configuration, if there is one, takes over again.</summary>
    Task<HirehubConnectionStatus> RemoveToken();

    /// <summary>Asks HireHub who the saved token belongs to. Never throws: a failure is the answer.</summary>
    Task<HirehubConnectionTest> Test();
}

[ScopedLifetime]
public sealed class HirehubConnectionService : LoggerContainer, IHirehubConnectionService
{
    private const int MinTokenLength = 8;
    private const int MaxTokenLength = 400;

    private readonly DataContext _context;
    private readonly HirehubSettings _settings;
    private readonly ISecretProtector _protector;
    private readonly IHirehubClientFactory _clients;

    public HirehubConnectionService(
        ILoggerFactory loggerFactory,
        DataContext context,
        HirehubSettings settings,
        ISecretProtector protector,
        IHirehubClientFactory clients)
        : base(loggerFactory)
    {
        _context = context.ThrowIfArgumentNull();
        _settings = settings.ThrowIfArgumentNull();
        _protector = protector.ThrowIfArgumentNull();
        _clients = clients.ThrowIfArgumentNull();
    }

    public async Task Load()
    {
        try
        {
            var row = await _context.HirehubConnection.AsNoTracking().OrderBy(x => x.CreatedTimestamp).FirstOrDefaultAsync();
            Apply(row);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            // The table may not exist yet (migrations not run) and the integration is optional.
            _logger.LogWarning(exception, "Could not read the stored HireHub connection; using configuration only.");
        }
    }

    public async Task<HirehubConnectionStatus> GetStatus()
    {
        await Load();
        return await BuildStatus();
    }

    public async Task<HirehubConnectionStatus> Save(string? apiToken, bool isEnabled, Guid? savedByFacilityUserId)
    {
        var token = apiToken?.Trim();
        if (!string.IsNullOrEmpty(token))
        {
            if (token.Length < MinTokenLength || token.Length > MaxTokenLength || token.Any(char.IsWhiteSpace))
            {
                throw new RequestValidationException(nameof(apiToken), "That does not look like a HireHub API token. Copy it from HireHub under Admin > Integrations.");
            }
        }

        var row = await _context.HirehubConnection.OrderBy(x => x.CreatedTimestamp).FirstOrDefaultAsync();
        var hasToken = !string.IsNullOrEmpty(token) || row?.EncryptedApiToken is not null;
        if (!hasToken)
        {
            throw new RequestValidationException(nameof(apiToken), "Enter the HireHub API token to save.");
        }

        if (row is null)
        {
            row = new DbEntity.HirehubConnection();
            _context.HirehubConnection.Add(row);
        }

        if (!string.IsNullOrEmpty(token))
        {
            row.EncryptedApiToken = _protector.Protect(token);
            row.TokenHint = token.Length <= 4 ? token : token[^4..];
            row.TokenSavedTimestamp = DateTime.UtcNow;
            row.SavedByFacilityUserId = savedByFacilityUserId;
        }

        row.IsEnabled = isEnabled;
        await _context.SaveChangesAsync();

        Apply(row);
        _logger.LogInformation("The HireHub connection was saved (enabled {Enabled}, token stored {TokenStored}).", isEnabled, !string.IsNullOrEmpty(token));
        return await BuildStatus();
    }

    public async Task<HirehubConnectionStatus> RemoveToken()
    {
        var row = await _context.HirehubConnection.OrderBy(x => x.CreatedTimestamp).FirstOrDefaultAsync();
        if (row is not null)
        {
            row.EncryptedApiToken = null;
            row.TokenHint = null;
            row.TokenSavedTimestamp = null;
            row.SavedByFacilityUserId = null;
            await _context.SaveChangesAsync();
        }

        Apply(row);
        _logger.LogInformation("The stored HireHub token was removed.");
        return await BuildStatus();
    }

    public async Task<HirehubConnectionTest> Test()
    {
        await Load();

        if (string.IsNullOrWhiteSpace(_settings.ApiToken))
        {
            return new HirehubConnectionTest { Message = "No HireHub API token is saved." };
        }

        try
        {
            var ping = await _clients.Create().Ping.PingAsync(null);
            return new HirehubConnectionTest
            {
                Succeeded = true,
                ClientName = ping.ClientName,
                TokenName = ping.TokenName,
                TokenExpiresAt = ping.TokenExpiresAt?.UtcDateTime,
            };
        }
        catch (ApiException<IntegrationProblem> exception)
        {
            var problem = exception.Result;
            return new HirehubConnectionTest
            {
                Message = problem?.Detail ?? problem?.Title ?? $"HireHub answered {exception.StatusCode}.",
                Code = problem?.Code,
            };
        }
        catch (ApiException exception)
        {
            return new HirehubConnectionTest
            {
                Message = exception.StatusCode == 401
                    ? "HireHub rejected this token. Check that it is current and was copied in full."
                    : $"HireHub answered {exception.StatusCode}.",
                Code = exception.StatusCode == 401 ? "unauthorized" : null,
            };
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            _logger.LogWarning(exception, "Testing the HireHub connection failed.");
            return new HirehubConnectionTest { Message = $"HireHub could not be reached: {exception.Message}" };
        }
    }

    private void Apply(DbEntity.HirehubConnection? row)
    {
        string? token = null;
        if (row?.EncryptedApiToken is { } encrypted)
        {
            token = _protector.Unprotect(encrypted);
            if (token is null)
            {
                _logger.LogWarning("The stored HireHub token could not be decrypted (was the JWT signing key changed?). Enter it again on the Admin screen.");
            }
        }

        _settings.ApplyStored(token, row?.IsEnabled ?? true);
    }

    private async Task<HirehubConnectionStatus> BuildStatus()
    {
        var row = await _context.HirehubConnection.AsNoTracking().OrderBy(x => x.CreatedTimestamp).FirstOrDefaultAsync();
        var hasStored = row?.EncryptedApiToken is not null && _protector.Unprotect(row.EncryptedApiToken) is not null;

        return new HirehubConnectionStatus
        {
            TokenSource = hasStored ? HirehubTokenSourceConstants.Stored : _settings.HasConfiguredToken ? HirehubTokenSourceConstants.Configuration : HirehubTokenSourceConstants.None,
            TokenHint = hasStored ? row!.TokenHint : null,
            TokenSavedTimestamp = hasStored ? row!.TokenSavedTimestamp : null,
            IsEnabled = _settings.Enabled && !string.IsNullOrWhiteSpace(_settings.ApiToken),
            IsConfigured = _settings.IsConfigured,
            BaseUrl = _settings.BaseUrl,
        };
    }
}
