using Nullref.Common.ModelBases.Exceptions;
using Nullref.LocumTenens.DataStorage.Services.Core.Features.Analytics.Models;
using Nullref.LocumTenens.DataStorage.Services.Core.Features.Analytics.Utilities;

namespace Nullref.LocumTenens.DataStorage.Services.Core.Features.Analytics.Services;

public interface IHiringAnalyticsService
{
    [QueryMethod]
    Task<HiringAnalyticsModel> Get(AnalyticsQueryModel query);
}

/// <summary>
/// The facility's hiring report: one facility, one window, one response.
/// </summary>
/// <remarks>
/// <para>
/// <b>Everything is aggregated in memory, deliberately.</b> Four narrow projections — the
/// facility's postings, the applications on them, and the interviews and offers on those — are
/// materialized with <c>ToListAsync</c>, and every count, bucket, median and mean below runs over
/// those lists. The in-memory provider backs the API's tests and cannot translate the grouped
/// aggregates, the ordering-by-position a median needs, or the week bucketing; pushing them into
/// SQL would mean a report that only works on PostgreSQL. What bounds the cost is the window —
/// <see cref="AnalyticsQueryModel.MaxWindowDays"/> and one facility's rows, never the whole board.
/// </para>
/// <para>
/// Different numbers read deliberately different subsets. <c>JobsPosted</c> and <c>FillRate</c>
/// read postings whose <c>PostedDate</c> is in the window; time-to-fill reads postings whose
/// <c>FilledDate</c> is in the window, because a posting put up in March and filled in May belongs
/// to May's time-to-fill; applications, the funnel and the source mix read applications
/// <i>created</i> in the window, while hires read applications whose status <i>moved</i> to Hired
/// inside it.
/// </para>
/// <para>
/// The interview and offer figures query <c>Interview</c> and <c>Offer</c> directly rather than
/// going through those features' services, and every one of them degrades to zero when there are
/// no rows. A facility that has not run an interview yet gets a block of zeroes, not an error
/// taking the rest of the report down with it.
/// </para>
/// </remarks>
[ScopedLifetime]
public class HiringAnalyticsService : ServiceBase, IHiringAnalyticsService
{
    private static readonly JobStatusConstants[] AllJobStatuses = Enum.GetValues<JobStatusConstants>();

    /// <summary>
    /// The five stages, and only five — rejection and withdrawal are exits rather than stages on
    /// this platform. See <see cref="JobApplicationStatusConstants"/>.
    /// </summary>
    private static readonly JobApplicationStatusConstants[] AllApplicationStatuses =
        Enum.GetValues<JobApplicationStatusConstants>();

    private static readonly ApplicationSourceConstants[] AllSources = Enum.GetValues<ApplicationSourceConstants>();

    public HiringAnalyticsService(IServiceConfiguration serviceConfiguration)
        : base(serviceConfiguration)
    {
    }

    public async Task<HiringAnalyticsModel> Get(AnalyticsQueryModel query)
    {
        query.Validate();

        var facilityUser = await GetCallerFacilityUser();
        var facilityId = facilityUser.FacilityId;

        var facility = await _context.Facility
            .AsNoTracking()
            .FirstOrDefaultAsync(x => x.Id == facilityId)
            .ThrowIfNotFoundAsync(nameof(_context.Facility));

        var (from, to) = ResolveWindow(query);

        // Materialize before anything else. See the class remarks: the in-memory provider the tests
        // run on cannot translate what follows.
        var jobFacts = await _context.Job
            .AsNoTracking()
            .Where(x => x.FacilityId == facilityId && !x.IsDeleted)
            .WhereAnyMatch(query.DisciplineFilter, x => x.DisciplineId)
            .WhereAnyMatch(query.SpecialtyFilter, x => x.SpecialtyId)
            .WhereAnyMatch(query.StateFilter, x => x.StateId)
            .WhereAnyMatch(query.JobFilter, x => x.Id)
            .Select(x => new JobFact
            {
                JobId = x.Id,
                ReferenceId = x.ReferenceId,
                Title = x.Title,
                SpecialtyId = x.SpecialtyId,
                StateId = x.StateId,
                Status = x.Status,
                PostedDate = x.PostedDate,
                FilledDate = x.FilledDate,
            })
            .ToListAsync();

        var applicationFacts = await _context.JobApplication
            .AsNoTracking()
            .Where(x => x.Job.FacilityId == facilityId && !x.Job.IsDeleted)
            .WhereAnyMatch(query.DisciplineFilter, x => x.Job.DisciplineId)
            .WhereAnyMatch(query.SpecialtyFilter, x => x.Job.SpecialtyId)
            .WhereAnyMatch(query.StateFilter, x => x.Job.StateId)
            .WhereAnyMatch(query.JobFilter, x => x.JobId)
            .Select(x => new ApplicationFact
            {
                JobId = x.JobId,
                SpecialtyId = x.Job.SpecialtyId,
                StateId = x.Job.StateId,
                Status = x.Status,
                Source = x.Source,
                CreatedTimestamp = x.CreatedTimestamp,
                StatusChangedTimestamp = x.StatusChangedTimestamp,
                ViewedTimestamp = x.ViewedTimestamp,
                IsWithdrawn = x.IsWithdrawn,
                IsArchived = x.IsArchived,
            })
            .ToListAsync();

        var interviewFacts = await _context.Interview
            .AsNoTracking()
            .Where(x => x.JobApplication.Job.FacilityId == facilityId && !x.JobApplication.Job.IsDeleted)
            .WhereAnyMatch(query.DisciplineFilter, x => x.JobApplication.Job.DisciplineId)
            .WhereAnyMatch(query.SpecialtyFilter, x => x.JobApplication.Job.SpecialtyId)
            .WhereAnyMatch(query.StateFilter, x => x.JobApplication.Job.StateId)
            .WhereAnyMatch(query.JobFilter, x => x.JobApplication.JobId)
            .Select(x => new InterviewFact
            {
                JobApplicationId = x.JobApplicationId,
                Status = x.Status,
                CreatedTimestamp = x.CreatedTimestamp,
            })
            .ToListAsync();

        var offerFacts = await _context.Offer
            .AsNoTracking()
            .Where(x => x.JobApplication.Job.FacilityId == facilityId && !x.JobApplication.Job.IsDeleted)
            .WhereAnyMatch(query.DisciplineFilter, x => x.JobApplication.Job.DisciplineId)
            .WhereAnyMatch(query.SpecialtyFilter, x => x.JobApplication.Job.SpecialtyId)
            .WhereAnyMatch(query.StateFilter, x => x.JobApplication.Job.StateId)
            .WhereAnyMatch(query.JobFilter, x => x.JobApplication.JobId)
            .Select(x => new OfferFact
            {
                JobApplicationId = x.JobApplicationId,
                Status = x.Status,
                CreatedTimestamp = x.CreatedTimestamp,
                ExtendedTimestamp = x.ExtendedTimestamp,
            })
            .ToListAsync();

        var postedInWindow = jobFacts
            .Where(x => x.PostedDate >= from && x.PostedDate <= to)
            .ToList();

        // A draft was never posted, so it is not in the numerator or the denominator of anything
        // that describes what reached a clinician. JobsByStatus below is the one place it counts,
        // because "how much of our board is still unwritten" is a real question.
        var jobsPosted = postedInWindow
            .Where(x => x.Status != JobStatusConstants.Draft)
            .ToList();

        var applications = applicationFacts
            .Where(x => x.CreatedTimestamp >= from && x.CreatedTimestamp <= to)
            .ToList();

        // The funnel counts only applications still in play, so this report and the facility
        // dashboard's status counts agree on what a stage means. Everything that arrived is still
        // in TotalApplications and the source mix — attribution is about what came in, not about
        // what survived.
        var liveApplications = applications
            .Where(x => !x.IsWithdrawn && !x.IsArchived)
            .ToList();

        var hires = applicationFacts
            .Where(x => x.Status == JobApplicationStatusConstants.Hired
                && x.EffectiveStatusTimestamp >= from
                && x.EffectiveStatusTimestamp <= to)
            .ToList();

        var jobsFilled = jobsPosted.Count(x => x.Status == JobStatusConstants.Filled);

        var timeToFillDays = jobFacts
            .Where(x => x.FilledDate is not null && x.FilledDate >= from && x.FilledDate <= to)
            .Select(x => (x.FilledDate!.Value - x.PostedDate).TotalDays)
            .Where(x => x >= 0)
            .ToList();

        var timeToFirstResponseHours = applications
            .Where(x => x.ViewedTimestamp is not null)
            .Select(x => (x.ViewedTimestamp!.Value - x.CreatedTimestamp).TotalHours)
            .Where(x => x >= 0)
            .ToList();

        return new HiringAnalyticsModel
        {
            FacilityId = facilityId,
            Facility = facility.Name,
            From = from.ToLocalDate(),
            To = to.ToLocalDate(),
            JobsPosted = jobsPosted.Count,
            JobsFilled = jobsFilled,
            FillRate = Utilities.Extensions.Share(jobsFilled, jobsPosted.Count),
            TotalApplications = applications.Count,
            TotalHires = hires.Count,
            JobsByStatus = BuildJobsByStatus(postedInWindow),
            Funnel = BuildFunnel(liveApplications),
            PerWeek = BuildPerWeek(from, to, applications, hires),
            MedianTimeToFillDays = timeToFillDays.Median(),
            MeanTimeToFillDays = timeToFillDays.Mean(),
            MedianTimeToFirstResponseHours = timeToFirstResponseHours.Median(),
            MeanTimeToFirstResponseHours = timeToFirstResponseHours.Mean(),
            SourceMix = BuildSourceMix(applications),
            TopJobs = BuildTopJobs(jobFacts, applications, hires, query.TopCount),
            TopSpecialties = BuildSpecialtyBreakdown(jobsPosted, applications, hires, query.TopCount),
            TopStates = BuildStateBreakdown(jobsPosted, applications, hires, query.TopCount),
            Conversion = BuildConversion(from, to, applications, interviewFacts, offerFacts),
        };
    }

    /// <summary>
    /// The window, clamped. Validation only catches a bad pair when the caller supplies both ends,
    /// so a caller who sends a far-future <c>To</c> and no <c>From</c> is clamped here rather than
    /// being handed a thousand weekly buckets.
    /// </summary>
    private static (DateTime From, DateTime To) ResolveWindow(AnalyticsQueryModel query)
    {
        var from = query.ResolvedFrom;
        var to = query.ResolvedTo;

        if (to < from) to = from;
        if ((to - from).TotalDays > AnalyticsQueryModel.MaxWindowDays)
            from = to.AddDays(-AnalyticsQueryModel.MaxWindowDays);

        return (from, to);
    }

    /// <summary>Every publishing state, zeroes included, so the client renders a fixed set of tiles.</summary>
    private static List<AnalyticsJobStatusModel> BuildJobsByStatus(List<JobFact> postedInWindow)
    {
        var counts = postedInWindow
            .GroupBy(x => x.Status)
            .ToDictionary(x => x.Key, x => x.Count());

        return AllJobStatuses
            .Select(x => x.ToJobStatusModel(counts.GetValueOrDefault(x)))
            .ToList();
    }

    /// <summary>Every stage, zeroes included, for the same reason.</summary>
    private static List<AnalyticsFunnelStageModel> BuildFunnel(List<ApplicationFact> applications)
    {
        var counts = applications
            .GroupBy(x => x.Status)
            .ToDictionary(x => x.Key, x => x.Count());

        return AllApplicationStatuses
            .Select(x => x.ToFunnelModel(counts.GetValueOrDefault(x), applications.Count))
            .ToList();
    }

    /// <summary>
    /// A continuous Monday-to-Monday series across the whole window. Empty weeks are emitted as
    /// zeroes rather than skipped — a line chart that omits a week draws a slope that never
    /// happened.
    /// </summary>
    private static List<AnalyticsWeekModel> BuildPerWeek(
        DateTime from, DateTime to, List<ApplicationFact> applications, List<ApplicationFact> hires)
    {
        var applicationsByWeek = applications
            .GroupBy(x => x.CreatedTimestamp.ToWeekStart())
            .ToDictionary(x => x.Key, x => x.Count());

        var hiresByWeek = hires
            .GroupBy(x => x.EffectiveStatusTimestamp.ToWeekStart())
            .ToDictionary(x => x.Key, x => x.Count());

        var series = new List<AnalyticsWeekModel>();
        var lastWeek = to.ToWeekStart();

        for (var week = from.ToWeekStart(); week <= lastWeek; week = week.AddDays(7))
        {
            series.Add(new AnalyticsWeekModel
            {
                WeekStart = week.ToLocalDate(),
                Applications = applicationsByWeek.GetValueOrDefault(week),
                Hires = hiresByWeek.GetValueOrDefault(week),
            });
        }

        return series;
    }

    private static List<AnalyticsSourceModel> BuildSourceMix(List<ApplicationFact> applications)
    {
        var counts = applications
            .GroupBy(x => x.Source)
            .ToDictionary(x => x.Key, x => x.Count());

        return AllSources
            .Select(x => x.ToSourceModel(counts.GetValueOrDefault(x), applications.Count))
            .ToList();
    }

    private static List<AnalyticsTopJobModel> BuildTopJobs(
        List<JobFact> jobFacts, List<ApplicationFact> applications, List<ApplicationFact> hires, int take)
    {
        var hiresByJob = hires.GroupBy(x => x.JobId).ToDictionary(x => x.Key, x => x.Count());
        var jobsById = jobFacts.ToDictionary(x => x.JobId);

        return applications
            .GroupBy(x => x.JobId)
            .Select(x => new { JobId = x.Key, Applications = x.Count(), Job = jobsById.GetValueOrDefault(x.Key) })
            .Where(x => x.Job is not null)
            .OrderByDescending(x => x.Applications)
            .ThenBy(x => x.Job!.Title)
            .Take(take)
            .Select(x => new AnalyticsTopJobModel
            {
                JobId = x.Job!.JobId,
                ReferenceId = x.Job.ReferenceId,
                Title = x.Job.Title,
                Status = x.Job.Status,
                Applications = x.Applications,
                Hires = hiresByJob.GetValueOrDefault(x.Job.JobId),
            })
            .ToList();
    }

    /// <summary>
    /// Only the specialties this facility actually touched in the window. A row of zeroes for one
    /// of the 257 specialties they have never staffed is noise on a report, which is the opposite
    /// of the funnel and the status tiles, where a zero is the point.
    /// </summary>
    private List<AnalyticsBreakdownModel> BuildSpecialtyBreakdown(
        List<JobFact> jobsPosted, List<ApplicationFact> applications, List<ApplicationFact> hires, int take)
    {
        var specialties = _serviceConfiguration.SpecialtyResolver.All.ToDictionary(x => x.Id);

        return BuildBreakdown(
            jobsPosted, applications, hires, take,
            x => x.SpecialtyId,
            x => x.SpecialtyId,
            (id, posted, filled, applied, hired) => specialties.TryGetValue(id, out var specialty)
                ? specialty.ToBreakdownModel(posted, filled, applied, hired)
                : null);
    }

    private List<AnalyticsBreakdownModel> BuildStateBreakdown(
        List<JobFact> jobsPosted, List<ApplicationFact> applications, List<ApplicationFact> hires, int take)
    {
        var states = _serviceConfiguration.StateResolver.All.ToDictionary(x => x.Id);

        return BuildBreakdown(
            jobsPosted, applications, hires, take,
            x => x.StateId,
            x => x.StateId,
            (id, posted, filled, applied, hired) => states.TryGetValue(id, out var state)
                ? state.ToBreakdownModel(posted, filled, applied, hired)
                : null);
    }

    /// <summary>
    /// The shape both breakdowns share: count once per key, then ask the caller to name the row.
    /// Grouping rather than walking the whole taxonomy once per row keeps this linear in the
    /// facility's own rows instead of in the 257 specialties the platform knows about. A key the
    /// caller cannot name — a taxonomy row deleted since the posting went up — is dropped rather
    /// than shown as a blank line.
    /// </summary>
    private static List<AnalyticsBreakdownModel> BuildBreakdown(
        List<JobFact> jobsPosted,
        List<ApplicationFact> applications,
        List<ApplicationFact> hires,
        int take,
        Func<JobFact, Guid> jobKey,
        Func<ApplicationFact, Guid> applicationKey,
        Func<Guid, int, int, int, int, AnalyticsBreakdownModel?> map)
    {
        var postedByKey = jobsPosted
            .GroupBy(jobKey)
            .ToDictionary(
                x => x.Key,
                x => (Posted: x.Count(), Filled: x.Count(j => j.Status == JobStatusConstants.Filled)));

        var applicationsByKey = applications.GroupBy(applicationKey).ToDictionary(x => x.Key, x => x.Count());
        var hiresByKey = hires.GroupBy(applicationKey).ToDictionary(x => x.Key, x => x.Count());

        return postedByKey.Keys
            .Union(applicationsByKey.Keys)
            .Select(id =>
            {
                var posted = postedByKey.GetValueOrDefault(id);
                return map(id, posted.Posted, posted.Filled, applicationsByKey.GetValueOrDefault(id), hiresByKey.GetValueOrDefault(id));
            })
            .Where(x => x is not null)
            .Select(x => x!)
            .OrderByDescending(x => x.Applications)
            .ThenByDescending(x => x.JobsPosted)
            .ThenBy(x => x.Name)
            .Take(take)
            .ToList();
    }

    /// <summary>
    /// Interview and offer conversion. An offer still in <see cref="OfferStatusConstants.Draft"/>
    /// has not been extended to anybody and is left out of every figure here — counting one would
    /// make a facility's acceptance rate depend on how many offers they are still drafting.
    /// </summary>
    private static AnalyticsConversionModel BuildConversion(
        DateTime from,
        DateTime to,
        List<ApplicationFact> applications,
        List<InterviewFact> interviewFacts,
        List<OfferFact> offerFacts)
    {
        var interviews = interviewFacts
            .Where(x => x.CreatedTimestamp >= from && x.CreatedTimestamp <= to)
            .ToList();

        var offers = offerFacts
            .Where(x => x.Status != OfferStatusConstants.Draft
                && x.EffectiveExtendedTimestamp >= from
                && x.EffectiveExtendedTimestamp <= to)
            .ToList();

        var applicationsInterviewed = interviews.Select(x => x.JobApplicationId).Distinct().Count();
        var applicationsOffered = offers.Select(x => x.JobApplicationId).Distinct().Count();
        var offersAccepted = offers.Count(x => x.Status == OfferStatusConstants.Accepted);

        return new AnalyticsConversionModel
        {
            ApplicationsInterviewed = applicationsInterviewed,
            InterviewsScheduled = interviews.Count,
            InterviewsCompleted = interviews.Count(x => x.Status == InterviewStatusConstants.Completed),
            ApplicationsOffered = applicationsOffered,
            OffersExtended = offers.Count,
            OffersAccepted = offersAccepted,
            OffersDeclined = offers.Count(x => x.Status == OfferStatusConstants.Declined),
            ApplicationToInterviewRate = Utilities.Extensions.Share(applicationsInterviewed, applications.Count),
            InterviewToOfferRate = Utilities.Extensions.Share(applicationsOffered, applicationsInterviewed),
            OfferAcceptanceRate = Utilities.Extensions.Share(offersAccepted, offers.Count),
        };
    }

    /// <summary>
    /// The caller's own seat, resolved from <c>UserContextService.UserId</c> rather than an
    /// argument. Every seat may read the report, <see cref="FacilityUserRoleConstants.Viewer"/>
    /// included — a read-only report is exactly what a Viewer is for. A deactivated seat still
    /// reads: the account is what was switched off, and this endpoint changes nothing.
    /// </summary>
    private async Task<DbEntity.FacilityUser> GetCallerFacilityUser()
    {
        var facilityUser = await _context.FacilityUser
            .AsNoTracking()
            .FirstOrDefaultAsync(x => x.Id == _userContextService.UserId);

        if (facilityUser is null)
            throw new ForbiddenException();

        return facilityUser;
    }
}

/// <summary>The columns of a posting the report reads. Projected in SQL, aggregated in memory.</summary>
internal sealed class JobFact
{
    public Guid JobId { get; set; }
    public string ReferenceId { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public Guid SpecialtyId { get; set; }
    public Guid StateId { get; set; }
    public JobStatusConstants Status { get; set; }
    public DateTime PostedDate { get; set; }
    public DateTime? FilledDate { get; set; }
}

/// <summary>The columns of an application the report reads.</summary>
internal sealed class ApplicationFact
{
    public Guid JobId { get; set; }
    public Guid SpecialtyId { get; set; }
    public Guid StateId { get; set; }
    public JobApplicationStatusConstants Status { get; set; }
    public ApplicationSourceConstants Source { get; set; }
    public DateTime CreatedTimestamp { get; set; }
    public DateTime? StatusChangedTimestamp { get; set; }
    public DateTime? ViewedTimestamp { get; set; }
    public bool IsWithdrawn { get; set; }
    public bool IsArchived { get; set; }

    /// <summary>
    /// When this application last moved stage. An application nobody has moved is still at
    /// <c>New</c>, and its submission is the only timestamp it has.
    /// </summary>
    public DateTime EffectiveStatusTimestamp => StatusChangedTimestamp ?? CreatedTimestamp;
}

/// <summary>The columns of an interview round the report reads.</summary>
internal sealed class InterviewFact
{
    public Guid JobApplicationId { get; set; }
    public InterviewStatusConstants Status { get; set; }
    public DateTime CreatedTimestamp { get; set; }
}

/// <summary>The columns of an offer the report reads.</summary>
internal sealed class OfferFact
{
    public Guid JobApplicationId { get; set; }
    public OfferStatusConstants Status { get; set; }
    public DateTime CreatedTimestamp { get; set; }
    public DateTime? ExtendedTimestamp { get; set; }

    /// <summary>
    /// When the offer went out. <c>OfferService</c> stamps <c>ExtendedTimestamp</c> as an offer
    /// leaves Draft, but a seeded or imported row can carry a non-Draft status without one, and
    /// dropping those would understate a facility's offer count. <c>OfferService</c> falls back
    /// the same way when it orders an application's offers.
    /// </summary>
    public DateTime EffectiveExtendedTimestamp => ExtendedTimestamp ?? CreatedTimestamp;
}
