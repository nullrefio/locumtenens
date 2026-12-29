namespace Nullref.LocumTenens.Integrations.Hirehub.Utilities;

/// <summary>
/// <c>JobApplication</c> to HireHub. The application's own text becomes the cover letter; the
/// clinician's professional profile - which HireHub's person has no fields for - rides along as
/// the supplemental answers recruiters see read-only on the application.
/// </summary>
public static class ApplicationExtensions
{
    public const int MaxCoverLetter = 10000;
    public const int MaxSource = 100;
    public const int MaxSupplementalAnswers = 50;
    public const int MaxSupplementalAnswer = 1000;

    /// <remarks>
    /// The clinician's licenses are not here: the clinician has no license collection to include, so
    /// the caller reads them with <see cref="LicensesFor"/> and hands them to <see cref="ToHirehubModel"/>.
    /// </remarks>
    public static IQueryable<DbEntity.JobApplication> WithHirehubIncludes(this IQueryable<DbEntity.JobApplication> query)
        => query
            .Include(x => x.Job).ThenInclude(x => x.Discipline)
            .Include(x => x.Job).ThenInclude(x => x.Specialty)
            .Include(x => x.Job).ThenInclude(x => x.JobType)
            .Include(x => x.Job).ThenInclude(x => x.State)
            .Include(x => x.Job).ThenInclude(x => x.Facility)
            .Include(x => x.Clinician).ThenInclude(x => x.State)
            .Include(x => x.Clinician).ThenInclude(x => x.Discipline)
            .Include(x => x.Clinician).ThenInclude(x => x.Specialty);

    /// <summary>The licenses of the given clinicians, with their states, grouped by clinician.</summary>
    public static async Task<ILookup<Guid, DbEntity.ClinicianStateLicense>> LicensesFor(this DataContext context, IEnumerable<Guid> clinicianIds)
    {
        var ids = clinicianIds.Distinct().ToList();
        var licenses = await context.ClinicianStateLicense.AsNoTracking()
            .Include(x => x.State)
            .Where(x => ids.Contains(x.ClinicianId))
            .ToListAsync();
        return licenses.ToLookup(x => x.ClinicianId);
    }

    /// <summary>
    /// The application as one item of HireHub's <c>POST /applications:batch</c>: the clinician and the job are referred to by
    /// the ids they were pushed under. The facility's private note, the pipeline status and the
    /// interviews and offers never leave - HireHub runs its own pipeline.
    /// </summary>
    public static BatchIntegrationApplicationItemModel ToHirehubModel(
        this DbEntity.JobApplication application,
        IEnumerable<DbEntity.ClinicianStateLicense> licenses,
        DateTime now) => new()
    {
        ExternalId = HirehubExternalId.For(application.Id),
        CandidateExternalId = HirehubExternalId.For(application.ClinicianId),
        JobExternalId = HirehubExternalId.For(application.JobId),
        CoverLetter = HirehubText.Clip(application.Text, MaxCoverLetter),
        Source = HirehubText.Clip(application.Source.ToHirehubSource(), MaxSource),
        AppliedAt = HirehubText.ToUtc(application.CreatedTimestamp),
        SupplementalAnswers = new Collection<IntegrationSupplementalAnswerModel>(
            application.Clinician.ToHirehubSupplementalAnswers(licenses, now)),
    };

    public static string ToHirehubSource(this ApplicationSourceConstants source) => source switch
    {
        ApplicationSourceConstants.Mobile => "Mobile",
        ApplicationSourceConstants.Referral => "Referral",
        ApplicationSourceConstants.Recruiter => "Recruiter",
        ApplicationSourceConstants.JobAlert => "Job alert",
        _ => "Website",
    };

    /// <summary>
    /// The clinician's profile as question-and-answer pairs, skipping anything they have not filled
    /// in. Licenses that are expired or rejected are not listed. Identifiers and immigration details
    /// (DEA, Medicaid, FCVS, visa, green card) never leave.
    /// </summary>
    public static List<IntegrationSupplementalAnswerModel> ToHirehubSupplementalAnswers(
        this DbEntity.Clinician clinician,
        IEnumerable<DbEntity.ClinicianStateLicense> licenses,
        DateTime now)
    {
        var answers = new List<IntegrationSupplementalAnswerModel>();

        void Add(string question, string? answer)
        {
            var clipped = HirehubText.Clip(answer, MaxSupplementalAnswer);
            if (clipped is not null && answers.Count < MaxSupplementalAnswers)
            {
                answers.Add(new IntegrationSupplementalAnswerModel { Question = question, Answer = clipped });
            }
        }

        Add("Headline", clinician.Headline);
        Add("Discipline", clinician.Discipline?.Name);
        Add("Specialty", clinician.Specialty?.Name);
        Add("Years of experience", clinician.YearsExperience?.ToString());
        Add("NPI number", clinician.NpiNumber);
        Add("Board status", clinician.ToBoardStatus());
        // The verified-or-not license rows win; the clinician's own self-reported list is the fallback
        // for a profile that has the states but no license rows.
        Add("Licensed states", licenses.ToLicensedStates(now) ?? clinician.ToSelfReportedStates());
        Add("Location", clinician.ToLocationText());
        Add("Available from", clinician.AvailableFrom?.ToString("yyyy-MM-dd"));
        Add("LinkedIn", clinician.LinkedInUrl);
        return answers;
    }

    /// <summary>"AZ, FL" from <c>Clinician.LicensedStateAbbrs</c>, or null when the list is empty.</summary>
    public static string? ToSelfReportedStates(this DbEntity.Clinician clinician)
    {
        var states = (clinician.LicensedStateAbbrs ?? [])
            .Where(x => !string.IsNullOrWhiteSpace(x))
            .Select(x => x.Trim().ToUpperInvariant())
            .Distinct()
            .Order()
            .ToList();
        return states.Count == 0 ? null : string.Join(", ", states);
    }

    /// <summary>"Board certified", "Board eligible", or nothing when the clinician is neither.</summary>
    public static string? ToBoardStatus(this DbEntity.Clinician clinician)
        => clinician.IsBoardCertified ? "Board certified" : clinician.IsBoardEligible ? "Board eligible" : null;

    /// <summary>
    /// "FL, GA (compact license held)" from the clinician's current, unrejected, non-training
    /// licenses. A license with no state row falls back to the state name as it was typed.
    /// </summary>
    public static string? ToLicensedStates(this IEnumerable<DbEntity.ClinicianStateLicense> licenses, DateTime now)
    {
        var current = licenses
            .Where(x => x.IsActive
                        && !x.IsTraining
                        && x.Status is not (LicenseStatusConstants.Expired or LicenseStatusConstants.Rejected)
                        && (x.ExpireDate is null || x.ExpireDate > now))
            .ToList();
        if (current.Count == 0) return null;

        var states = string.Join(", ", current.Select(x => x.State?.Abbr ?? x.StateName).Distinct().Order());
        return current.Any(x => x.IsCompact) ? $"{states} (compact license held)" : states;
    }

    private static string? ToLocationText(this DbEntity.Clinician clinician)
    {
        var city = clinician.City?.Trim();
        var state = clinician.State?.Abbr;
        if (string.IsNullOrEmpty(city)) return state;
        return string.IsNullOrEmpty(state) ? city : $"{city}, {state}";
    }

    public static DateTime SourceUpdated(this DbEntity.JobApplication application) => JobExtensions.Latest(application.ModifiedTimestamp, application.CreatedTimestamp);
}
