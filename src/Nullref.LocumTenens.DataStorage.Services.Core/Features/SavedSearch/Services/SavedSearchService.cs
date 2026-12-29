using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.Logging;
using Nullref.LocumTenens.DataStorage.Services.Core.Features.Job.Models;
using Nullref.LocumTenens.DataStorage.Services.Core.Features.Job.Services;
using Nullref.LocumTenens.DataStorage.Services.Core.Features.SavedSearch.Models;
using Nullref.LocumTenens.DataStorage.Services.Core.Features.Notification.Models;
using Nullref.LocumTenens.DataStorage.Services.Core.Features.Notification.Services;
using Nullref.LocumTenens.DataStorage.Services.Core.Features.SavedSearch.Utilities;

namespace Nullref.LocumTenens.DataStorage.Services.Core.Features.SavedSearch.Services;

public interface ISavedSearchService
{
    [QueryMethod]
    Task<ListItemsModel<SavedSearchModel>> Get();
    [CommandMethod]
    Task<SavedSearchModel> Create(WriteSavedSearchModel model);
    [CommandMethod]
    Task<SavedSearchModel> Update(Guid savedSearchId, WriteSavedSearchModel model);
    [CommandMethod]
    Task Delete(Guid savedSearchId);
    [QueryMethod]
    Task<PaginatedResponseModel<JobListModel>> GetResults(Guid savedSearchId);
    Task<int> DispatchAlerts(int maxSearches = 500);
}

/// <summary>
/// A clinician's named searches, and the job alerts behind them.
/// </summary>
/// <remarks>
/// <para>
/// This is the feature that turns a job board from something a clinician visits into something
/// that reaches them. It is also the reason <c>JobListQueryModel</c> carries
/// <c>PostedDateFrom</c>: "what is new since I last looked" is not expressible with any of the
/// other date filters, which are all about when an assignment runs.
/// </para>
/// <para>
/// <see cref="GetResults"/> is what clears a badge, because running the search is the only honest
/// proof the clinician actually looked. <see cref="DispatchAlerts"/> is the sweep that would tell
/// them there is something to look at — it is written and tested, and <b>nothing calls it</b>:
/// there is no scheduler in this solution. It is deliberately a plain service method rather than an
/// endpoint, because a scheduled job calling a public endpoint is a scheduled job with a credential
/// to leak, and because "the system" is not a caller this layer has any way to authorize.
/// </para>
/// </remarks>
[ScopedLifetime]
public class SavedSearchService : ServiceBase, ISavedSearchService
{
    private const int MaxSavedSearchesPerClinician = 25;

    private static readonly JsonSerializerOptions SerializerOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        Converters = { new JsonStringEnumConverter() },
    };

    /// <summary>
    /// How many matches an alert names before it stops counting. A clinician who asked for "any
    /// Family Practice posting" does not need an exact number in a notification — "50+" and "63"
    /// lead to the same click, and the second costs a full count on every sweep.
    /// </summary>
    private const int AlertMatchCeiling = 50;

    private readonly IJobService _jobService;
    private readonly INotificationService _notificationService;

    public SavedSearchService(
        IServiceConfiguration serviceConfiguration,
        INotificationService notificationService,
        IJobService jobService)
        : base(serviceConfiguration)
    {
        _notificationService = notificationService.ThrowIfArgumentNull();
        _jobService = jobService.ThrowIfArgumentNull();
    }

    public async Task<ListItemsModel<SavedSearchModel>> Get()
    {
        var clinicianId = _userContextService.UserId;

        var entities = await _context.SavedSearch
            .AsNoTracking()
            .Where(x => x.ClinicianId == clinicianId)
            .OrderBy(x => x.Name)
            .ToListAsync();

        var models = new List<SavedSearchModel>(entities.Count);
        foreach (var entity in entities)
            models.Add(entity.ToModel(await CountNewMatches(entity)));

        return models.ToListModel(new SearchCriteriaModel());
    }

    public async Task<SavedSearchModel> Create(WriteSavedSearchModel model)
    {
        model.Validate();

        var clinicianId = _userContextService.UserId;

        var count = await _context.SavedSearch.AsNoTracking().CountAsync(x => x.ClinicianId == clinicianId);
        if (count >= MaxSavedSearchesPerClinician)
        {
            throw new Nullref.Common.ModelBases.Exceptions.EntityInUseException(
                $"You can keep up to {MaxSavedSearchesPerClinician} saved searches. Delete one to add another.");
        }

        var entity = new DbEntity.SavedSearch
        {
            ClinicianId = clinicianId,
            Name = model.Name,
            QueryJson = Serialize(model.Query),
            AlertsEnabled = model.AlertsEnabled,
            // Stamped at creation so the badge counts jobs posted from now on, not the entire
            // back catalog the search happens to match.
            LastMatchTimestamp = _dateService.CurrentDate,
        };

        _context.SavedSearch.Add(entity);
        await _context.SaveChangesAsync();

        return entity.ToModel(0);
    }

    public async Task<SavedSearchModel> Update(Guid savedSearchId, WriteSavedSearchModel model)
    {
        model.Validate();

        var entity = await LoadOwned(savedSearchId);

        entity.Name = model.Name;
        entity.QueryJson = Serialize(model.Query);
        entity.AlertsEnabled = model.AlertsEnabled;

        await _context.SaveChangesAsync();

        return entity.ToModel(await CountNewMatches(entity));
    }

    public async Task Delete(Guid savedSearchId)
    {
        var entity = await LoadOwned(savedSearchId);
        _context.SavedSearch.Remove(entity);
        await _context.SaveChangesAsync();
    }

    /// <summary>
    /// Runs a saved search and, in doing so, clears its badge. This — not the ordinary job search
    /// with the same filters — is what marks the results seen, so the count only drops because the
    /// clinician actually opened them.
    /// </summary>
    public async Task<PaginatedResponseModel<JobListModel>> GetResults(Guid savedSearchId)
    {
        var entity = await LoadOwned(savedSearchId);

        var query = Deserialize(entity.QueryJson);
        var results = await _jobService.Get(query);

        entity.LastRunTimestamp = _dateService.CurrentDate;
        entity.LastMatchTimestamp = _dateService.CurrentDate;
        await _context.SaveChangesAsync();

        return results;
    }

    /// <summary>
    /// The job-alert sweep: every saved search with alerts on that has matched something new since
    /// it was last looked at, notified once. Returns how many notifications it raised.
    /// </summary>
    /// <remarks>
    /// <para>
    /// <b>Nothing calls this.</b> There is no scheduler, no Hangfire and no hosted service in this
    /// solution, so until a worker or a cron-driven console app exists this is a method with no
    /// caller — which is the honest state to leave it in rather than pretending the feature ships.
    /// Whatever ends up calling it should run it daily at most: an alert that arrives hourly is an
    /// alert that gets muted.
    /// </para>
    /// <para>
    /// The sweep stamps <c>LastRunTimestamp</c> on every search it evaluated but moves
    /// <c>LastMatchTimestamp</c> <b>only</b> for the ones it actually notified about. That is the
    /// whole difference between the two columns: a search that matched nothing keeps its old
    /// watermark, so the next sweep still sees anything posted in between. Advancing the watermark
    /// on every run would silently swallow a posting that appeared while the sweep was mid-flight.
    /// </para>
    /// <para>
    /// A failure on one search does not stop the sweep. One clinician's corrupt query JSON, or one
    /// notification that could not be delivered, should not mean nobody else hears about anything —
    /// which is the same reasoning that makes <c>LoggingNotificationService</c> never throw.
    /// </para>
    /// </remarks>
    public async Task<int> DispatchAlerts(int maxSearches = 500)
    {
        var due = await _context.SavedSearch
            .Include(x => x.Clinician)
            .Where(x => x.AlertsEnabled && x.Clinician.IsActive)
            .OrderBy(x => x.LastRunTimestamp ?? DateTime.MinValue)
            .Take(maxSearches)
            .ToListAsync();

        var dispatched = 0;
        var now = _dateService.CurrentDate;

        foreach (var entity in due)
        {
            entity.LastRunTimestamp = now;

            int matches;
            try
            {
                matches = await CountNewMatches(entity, AlertMatchCeiling);
            }
            catch (Exception exception)
            {
                _logger.LogWarning(
                    exception,
                    "Saved search {SavedSearchId} could not be evaluated during the alert sweep.",
                    entity.Id);
                continue;
            }

            if (matches == 0) continue;

            await _notificationService.NotifyClinician(entity.ClinicianId, new NotificationMessage
            {
                Category = NotificationCategoryConstants.JobAlert,
                Title = matches == 1
                    ? $"1 new job matches \"{entity.Name}\""
                    : $"{matches}{(matches >= AlertMatchCeiling ? "+" : string.Empty)} new jobs match \"{entity.Name}\"",
                Body = "Open the search to see what has been posted since you last looked.",
                Data =
                {
                    ["savedSearchId"] = entity.Id.ToString(),
                    ["matchCount"] = matches.ToString(),
                },
            });

            // Only now, and only for a search somebody was actually told about.
            entity.LastMatchTimestamp = now;
            dispatched++;
        }

        await _context.SaveChangesAsync();
        return dispatched;
    }

    /// <summary>
    /// How many matching jobs have been posted since the clinician last looked. Compares against
    /// <c>LastMatchTimestamp</c> rather than <c>LastRunTimestamp</c> deliberately — a job posted
    /// while a sweep was mid-flight would otherwise fall between the two and be skipped forever.
    /// </summary>
    private async Task<int> CountNewMatches(DbEntity.SavedSearch entity, int? ceiling = null)
    {
        if (entity.LastMatchTimestamp is not { } since) return 0;

        var query = Deserialize(entity.QueryJson);
        query.PostedDateFrom = since.ToLocalDateTime();
        query.PageSize = 1;
        query.PageNumber = 1;

        var results = await _jobService.Get(query);
        return ceiling is { } cap ? Math.Min(results.TotalItems, cap) : results.TotalItems;
    }

    private async Task<DbEntity.SavedSearch> LoadOwned(Guid savedSearchId)
    {
        var clinicianId = _userContextService.UserId;

        // Scoped by owner in the predicate rather than checked afterwards: a saved search that is
        // not yours is indistinguishable from one that does not exist, which is the right answer.
        return await _context.SavedSearch
            .FirstOrDefaultAsync(x => x.Id == savedSearchId && x.ClinicianId == clinicianId)
            .ThrowIfNotFoundAsync(nameof(_context.SavedSearch));
    }

    private static string Serialize(JobListQueryModel query)
    {
        // Paging and sort are dropped: a saved search is criteria, not a position in a result list.
        query.PageNumber = 0;
        query.PageSize = 0;
        return JsonSerializer.Serialize(query, SerializerOptions);
    }

    /// <summary>
    /// A search saved by an older or newer client should cost at most one filter, never the whole
    /// row — unknown properties are ignored and a corrupt payload degrades to an unfiltered
    /// search rather than throwing in the middle of a list.
    /// </summary>
    private static JobListQueryModel Deserialize(string json)
    {
        try
        {
            return JsonSerializer.Deserialize<JobListQueryModel>(json, SerializerOptions) ?? new JobListQueryModel();
        }
        catch (JsonException)
        {
            return new JobListQueryModel();
        }
    }
}
