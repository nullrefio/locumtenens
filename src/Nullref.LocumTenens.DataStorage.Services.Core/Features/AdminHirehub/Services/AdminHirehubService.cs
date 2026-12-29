using System.Text.Json;
using Microsoft.Extensions.Logging;
using Nullref.Analyzers.CommandQueryGenerator;
using Nullref.LocumTenens.DataStorage.Services.Core.Features.AdminHirehub.Models;
using Nullref.LocumTenens.Integrations.Hirehub.Models;
using Nullref.LocumTenens.Integrations.Hirehub.Services;

namespace Nullref.LocumTenens.DataStorage.Services.Core.Features.AdminHirehub.Services;

public interface IAdminHirehubService
{
    [QueryMethod]
    Task<AdminHirehubConnectionModel> GetConnection();
    [CommandMethod]
    Task<AdminHirehubConnectionModel> UpdateConnection(UpdateHirehubConnectionModel model);
    [CommandMethod]
    Task<AdminHirehubConnectionModel> DeleteToken();
    [CommandMethod]
    Task<AdminHirehubTestModel> Test();
    [CommandMethod]
    Task<AdminHirehubSyncModel> Sync(ExecuteHirehubSyncModel model);
    [QueryMethod]
    Task<ListItemsModel<AdminHirehubSyncModel>> GetSyncs();
}

/// <summary>
/// The Admin section's HireHub tab, for site admins only: the API token, a connection test, and the
/// Sync button. A thin facade; the work is in <see cref="IHirehubConnectionService"/> and
/// <see cref="IHirehubSyncRunService"/> (the latter only records the request - the background worker
/// does the sending).
/// </summary>
[ScopedLifetime]
public class AdminHirehubService : ServiceBase, IAdminHirehubService
{
    private const int RecentRuns = 10;
    private static readonly JsonSerializerOptions s_json = new(JsonSerializerDefaults.Web);

    private readonly IHirehubConnectionService _connection;
    private readonly IHirehubSyncRunService _runs;

    public AdminHirehubService(
        IServiceConfiguration serviceConfiguration,
        IHirehubConnectionService connection,
        IHirehubSyncRunService runs)
        : base(serviceConfiguration)
    {
        _connection = connection.ThrowIfArgumentNull();
        _runs = runs.ThrowIfArgumentNull();
    }

    public async Task<AdminHirehubConnectionModel> GetConnection()
    {
        await GetCallerSiteAdmin();
        return ToModel(await _connection.GetStatus());
    }

    public async Task<AdminHirehubConnectionModel> UpdateConnection(UpdateHirehubConnectionModel model)
    {
        model.Validate();
        var caller = await GetCallerSiteAdmin();

        var status = await _connection.Save(model.ApiToken, model.IsEnabled, caller.Id);
        _logger.LogInformation(
            "Site admin {AdminId} saved the HireHub connection (token changed: {TokenChanged}, enabled: {Enabled}).",
            caller.Id, !string.IsNullOrWhiteSpace(model.ApiToken), model.IsEnabled);
        return ToModel(status);
    }

    public async Task<AdminHirehubConnectionModel> DeleteToken()
    {
        var caller = await GetCallerSiteAdmin();
        var status = await _connection.RemoveToken();
        _logger.LogInformation("Site admin {AdminId} removed the stored HireHub token.", caller.Id);
        return ToModel(status);
    }

    public async Task<AdminHirehubTestModel> Test()
    {
        await GetCallerSiteAdmin();
        var result = await _connection.Test();
        return new AdminHirehubTestModel
        {
            Succeeded = result.Succeeded,
            ClientName = result.ClientName,
            TokenName = result.TokenName,
            TokenExpiresAt = result.TokenExpiresAt?.ToLocalDateTime(),
            Message = result.Message,
            Code = result.Code,
        };
    }

    public async Task<AdminHirehubSyncModel> Sync(ExecuteHirehubSyncModel model)
    {
        model.Validate();
        var caller = await GetCallerSiteAdmin();

        var run = await _runs.Queue(caller.Id, model.FullSync);
        _logger.LogInformation("Site admin {AdminId} queued HireHub sync {RunId} (full: {Full}).", caller.Id, run.Id, model.FullSync);
        return await ToModel(run);
    }

    public async Task<ListItemsModel<AdminHirehubSyncModel>> GetSyncs()
    {
        await GetCallerSiteAdmin();

        var runs = await _runs.GetRecent(RecentRuns);
        var models = new List<AdminHirehubSyncModel>(runs.Count);
        foreach (var run in runs) models.Add(await ToModel(run));
        return models.ToListModel(new SearchCriteriaModel());
    }

    private static AdminHirehubConnectionModel ToModel(HirehubConnectionStatus status) => new()
    {
        TokenSource = status.TokenSource,
        HasToken = status.TokenSource != HirehubTokenSourceConstants.None,
        TokenHint = status.TokenHint,
        TokenSavedTimestamp = status.TokenSavedTimestamp?.ToLocalDateTime(),
        IsEnabled = status.IsEnabled,
        CanSync = status.IsConfigured,
        BaseUrl = status.BaseUrl,
    };

    private async Task<AdminHirehubSyncModel> ToModel(DbEntity.HirehubSyncRun run)
    {
        string? requestedBy = null;
        if (run.RequestedByFacilityUserId is { } seatId)
        {
            requestedBy = await _context.FacilityUser.AsNoTracking()
                .Where(x => x.Id == seatId)
                .Select(x => x.FirstName + " " + x.LastName)
                .FirstOrDefaultAsync();
        }

        var progress = Parse(run.ResultJson);
        return new AdminHirehubSyncModel
        {
            Id = run.Id,
            Status = run.Status,
            RequestedBy = requestedBy,
            Since = run.Since?.ToLocalDateTime(),
            RequestedTimestamp = run.CreatedTimestamp.ToLocalDateTime(),
            StartedTimestamp = run.StartedTimestamp?.ToLocalDateTime(),
            FinishedTimestamp = run.FinishedTimestamp?.ToLocalDateTime(),
            Stage = run.Stage,
            Message = run.Message,
            Users = ToModel(progress.Users),
            Candidates = ToModel(progress.Candidates),
            Jobs = ToModel(progress.Jobs),
            Applications = ToModel(progress.Applications),
            Failures = progress.Failures
                .Select(x => new AdminHirehubFailureModel { Stage = x.Stage, EntityId = x.EntityId, Code = x.Code, Message = x.Message })
                .ToList(),
        };
    }

    private static HirehubRunProgress Parse(string? json)
    {
        if (string.IsNullOrWhiteSpace(json)) return new HirehubRunProgress();
        try
        {
            return JsonSerializer.Deserialize<HirehubRunProgress>(json, s_json) ?? new HirehubRunProgress();
        }
        catch (JsonException)
        {
            return new HirehubRunProgress();
        }
    }

    private static AdminHirehubStageModel ToModel(HirehubStageProgress stage) => new()
    {
        Started = stage.Started,
        Finished = stage.Finished,
        Planned = stage.Planned,
        Created = stage.Created,
        Updated = stage.Updated,
        Unchanged = stage.Unchanged,
        Skipped = stage.Skipped,
        Failed = stage.Failed,
        InvitesSent = stage.InvitesSent,
        ResumesUploaded = stage.ResumesUploaded,
        StartedTimestamp = stage.StartedTimestamp?.ToLocalDateTime(),
        FinishedTimestamp = stage.FinishedTimestamp?.ToLocalDateTime(),
    };
}
