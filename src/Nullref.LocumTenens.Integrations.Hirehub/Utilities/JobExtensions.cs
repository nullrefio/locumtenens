using System.Text;

namespace Nullref.LocumTenens.Integrations.Hirehub.Utilities;

/// <summary>
/// <c>Job</c> to HireHub. HireHub's job has a dozen fields; the board's has many more. What maps
/// one to one is sent as its own field, and the assignment details HireHub has no place for
/// (setting, hours, call, openings, telehealth, board certification, reference id) are written into the
/// plain-text description so a recruiter still sees them.
/// </summary>
public static class JobExtensions
{
    public const int MaxLocation = 200;
    public const int MaxSpecialty = 200;
    public const int MaxFacility = 250;
    public const int MaxEmploymentType = 100;
    public const int MaxShift = 200;
    public const int MaxExternalUrl = 2000;

    /// <summary>Whether every navigation the mapper reads is loaded. Lazy loading is off, so a missing one is a null reference at map time.</summary>
    public static bool IsLoadedForHirehub(this DbEntity.Job job)
        => job.Discipline is not null
           && job.Specialty is not null
           && job.JobType is not null
           && job.State is not null
           && job.Facility is not null;

    public static IQueryable<DbEntity.Job> WithHirehubIncludes(this IQueryable<DbEntity.Job> query)
        => query
            .Include(x => x.Discipline)
            .Include(x => x.Specialty)
            .Include(x => x.JobType)
            .Include(x => x.State)
            .Include(x => x.Facility)
            .Include(x => x.CreatedByFacilityUser);

    /// <summary>
    /// The HireHub status for a job, or null when the job should not be in HireHub at all.
    /// A draft is never public, so it stays here; a soft-deleted or inactive job is cancelled
    /// rather than left open.
    /// </summary>
    public static IntegrationJobStatusConstants? ToHirehubStatus(this DbEntity.Job job)
    {
        if (job.Status == JobStatusConstants.Draft) return null;
        if (job.IsDeleted || !job.IsActive) return IntegrationJobStatusConstants.Cancelled;

        return job.Status switch
        {
            JobStatusConstants.Published => IntegrationJobStatusConstants.Open,
            JobStatusConstants.Paused => IntegrationJobStatusConstants.OnHold,
            JobStatusConstants.Filled => IntegrationJobStatusConstants.Filled,
            JobStatusConstants.Closed => IntegrationJobStatusConstants.Closed,
            _ => IntegrationJobStatusConstants.OnHold,
        };
    }

    public static CompensationPeriodConstants ToHirehubPeriod(this CompUnitConstants unit) => unit switch
    {
        CompUnitConstants.Hour => CompensationPeriodConstants.Hourly,
        CompUnitConstants.Day => CompensationPeriodConstants.Daily,
        CompUnitConstants.Year => CompensationPeriodConstants.Annual,
        _ => CompensationPeriodConstants.Weekly,
    };

    /// <summary>
    /// The job as one item of HireHub's <c>POST /jobs:batch</c> (the only way to write a job; its
    /// external id is the row's own), or null for a draft (see <see cref="ToHirehubStatus"/>).
    /// Requires the navigations <see cref="WithHirehubIncludes"/> loads.
    /// </summary>
    public static BatchIntegrationJobItemModel? ToHirehubModel(this DbEntity.Job job, HirehubSettings settings)
    {
        var status = job.ToHirehubStatus();
        if (status is null) return null;

        var compensation = job.ToHirehubCompensation(settings);
        var externalUrl = job.ToPublicUrl(settings);

        return new BatchIntegrationJobItemModel
        {
            ExternalId = HirehubExternalId.For(job.Id),
            Title = HirehubText.Clip(job.Title, DbEntity.Job.MaxLengthValues.Title) ?? job.ReferenceId,
            Summary = HirehubText.Clip(job.Summary, DbEntity.Job.MaxLengthValues.Summary),
            Description = job.ToHirehubDescription(),
            Location = HirehubText.Clip(job.ToLocationText(), MaxLocation),
            Specialty = HirehubText.Clip($"{job.Discipline.Name} - {job.Specialty.Name}", MaxSpecialty),
            Facility = HirehubText.Clip(job.Facility.Name, MaxFacility),
            EmploymentType = HirehubText.Clip(job.JobType.Name, MaxEmploymentType),
            StartDate = DateOnly.FromDateTime(job.StartDate),
            DurationWeeks = job.DurationWeeks,
            Shift = HirehubText.Clip(job.Shift, MaxShift),
            Compensation = compensation,
            Status = status,
            // HireHub refuses to list a job on the career site without a pay range and a link back.
            PostToCareerSite = settings.PostJobsToCareerSite
                               && status == IntegrationJobStatusConstants.Open
                               && compensation is not null
                               && externalUrl is not null,
            ExternalUrl = externalUrl,
            ExternalRecruiterUserId = job.ToHirehubRecruiter(),
            SourceUpdatedAt = HirehubText.ToUtc(job.SourceUpdated()),
        };
    }

    /// <summary>
    /// The seat that created the job, as the id the user stage pushed it under - HireHub makes that
    /// person the job's recruiter. Null (which leaves HireHub's recruiter as it is) when the job has
    /// no author or the seat is deactivated, because HireHub refuses an inactive user as a recruiter.
    /// </summary>
    public static string? ToHirehubRecruiter(this DbEntity.Job job)
        => job.CreatedByFacilityUser is { IsActive: true } creator ? HirehubExternalId.For(creator.Id) : null;

    /// <summary>"City, ST", or the state's name when the posting has no city.</summary>
    public static string ToLocationText(this DbEntity.Job job)
        => string.IsNullOrWhiteSpace(job.City) ? job.State.Name : $"{job.City.Trim()}, {job.State.Abbr}";

    /// <summary>All four members or nothing - HireHub rejects a half-filled object. A posting with no pay range sends none.</summary>
    public static IntegrationCompensationModel? ToHirehubCompensation(this DbEntity.Job job, HirehubSettings settings)
    {
        var max = job.CompValueMax ?? job.CompValue;
        if (job.CompValue <= 0 && max <= 0) return null;
        return new IntegrationCompensationModel
        {
            Min = job.CompValue,
            Max = Math.Max(job.CompValue, max),
            Currency = settings.Currency,
            Period = job.CompUnit.ToHirehubPeriod(),
        };
    }

    /// <summary>The job's page on the public site: what the website's <c>jobPath</c> builds (<c>/allergy-jobs/dnp/arkansas/job-4K9QXTA2</c>).</summary>
    public static string? ToPublicUrl(this DbEntity.Job job, HirehubSettings settings)
    {
        if (string.IsNullOrWhiteSpace(settings.SiteBaseUrl)) return null;
        var url = $"{settings.SiteBaseUrl.TrimEnd('/')}/{job.Specialty.Slug}-jobs/{job.Discipline.Slug}/{job.State.Slug}/job-{job.ReferenceId}";
        return url.Length <= MaxExternalUrl ? url : null;
    }

    /// <summary>
    /// The job's description paragraphs, then its requirements, then the details HireHub has no
    /// field for - plain text throughout, because HireHub shows it on its public career site.
    /// </summary>
    public static string? ToHirehubDescription(this DbEntity.Job job)
    {
        var text = new StringBuilder();

        foreach (var paragraph in (job.Description ?? []).Select(HirehubText.PlainText).Where(x => x.Length > 0))
        {
            text.AppendLine(paragraph).AppendLine();
        }

        var requirements = (job.Requirements ?? []).Select(HirehubText.PlainText).Where(x => x.Length > 0).ToList();
        if (requirements.Count > 0)
        {
            text.AppendLine("Requirements");
            foreach (var requirement in requirements) text.AppendLine($"- {requirement}");
            text.AppendLine();
        }

        var highlights = (job.Highlights ?? []).Select(HirehubText.PlainText).Where(x => x.Length > 0).ToList();
        if (highlights.Count > 0)
        {
            text.AppendLine("Highlights");
            foreach (var highlight in highlights) text.AppendLine($"- {highlight}");
            text.AppendLine();
        }

        text.AppendLine("Assignment details");
        text.AppendLine($"Reference ID: {job.ReferenceId}");
        text.AppendLine($"Discipline: {job.Discipline.Name}");
        if (!string.IsNullOrWhiteSpace(job.Setting)) text.AppendLine($"Setting: {job.Setting.Trim()}");
        if (!string.IsNullOrWhiteSpace(job.HoursPerWeek)) text.AppendLine($"Hours per week: {job.HoursPerWeek.Trim()}");
        if (!string.IsNullOrWhiteSpace(job.Call)) text.AppendLine($"Call: {job.Call.Trim()}");
        text.AppendLine($"Open positions: {job.OpenPositions}");
        if (job.EndDate is { } end) text.AppendLine($"End date: {end:yyyy-MM-dd}");
        if (job.IsTelehealth) text.AppendLine("Telehealth: Yes");
        text.AppendLine($"Board certification required: {(job.IsBoardCertificationRequired ? "Yes" : "No")}");
        if (job.IsHot) text.AppendLine("Urgent: Yes");

        return HirehubText.Clip(text.ToString(), int.MaxValue);
    }

    /// <summary>
    /// When the row last changed in our database, for HireHub's stale-write guard: an older push
    /// can never roll back a newer one.
    /// </summary>
    public static DateTime SourceUpdated(this DbEntity.Job job) => Latest(job.ModifiedTimestamp, job.CreatedTimestamp);

    internal static DateTime Latest(DateTime? modified, DateTime created)
        => modified is { } m && m > created ? m : created;
}
