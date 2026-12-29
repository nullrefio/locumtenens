namespace Nullref.LocumTenens.Integrations.Hirehub.Utilities;

/// <summary>
/// <c>Clinician</c> to HireHub. HireHub's person is a name, an email and a phone number; the
/// clinician's profile (discipline, licenses, NPI, ...) travels with each application instead, as
/// supplemental answers - see <see cref="ApplicationExtensions.ToHirehubSupplementalAnswers"/>.
/// The password hash and every other account field stay here.
/// </summary>
public static class ClinicianExtensions
{
    public const int MaxName = 100;
    public const int MaxEmail = 300;
    public const int MaxPhone = 40;

    /// <remarks>
    /// The clinician has no license collection to include (<see cref="DbEntity.ClinicianStateLicense"/>
    /// points at the clinician, not the other way round), so the licenses are read separately - see
    /// <c>HirehubApplicationService</c>.
    /// </remarks>
    public static IQueryable<DbEntity.Clinician> WithHirehubIncludes(this IQueryable<DbEntity.Clinician> query)
        => query
            .Include(x => x.State)
            .Include(x => x.Discipline)
            .Include(x => x.Specialty);

    /// <summary>The mobile number when there is one, else the home number.</summary>
    public static string? ToHirehubPhone(this DbEntity.Clinician clinician)
        => HirehubText.Clip(string.IsNullOrWhiteSpace(clinician.PhoneMobile) ? clinician.PhoneHome : clinician.PhoneMobile, MaxPhone);

    /// <summary>The clinician as one item of HireHub's <c>POST /candidates:batch</c>.</summary>
    public static BatchIntegrationCandidateItemModel ToHirehubModel(this DbEntity.Clinician clinician) => new()
    {
        ExternalId = HirehubExternalId.For(clinician.Id),
        FirstName = HirehubText.Clip(clinician.FirstName, MaxName) ?? string.Empty,
        LastName = HirehubText.Clip(clinician.LastName, MaxName) ?? string.Empty,
        Email = HirehubText.Clip(clinician.Email, MaxEmail) ?? string.Empty,
        Phone = clinician.ToHirehubPhone(),
        SourceUpdatedAt = HirehubText.ToUtc(clinician.SourceUpdated()),
    };

    public static DateTime SourceUpdated(this DbEntity.Clinician clinician) => JobExtensions.Latest(clinician.ModifiedTimestamp, clinician.CreatedTimestamp);

    /// <summary>
    /// Whether a stored document is one HireHub takes as a resume: a resume or CV that is a PDF, DOC
    /// or DOCX of at most 10 MB. The site also accepts images, which HireHub does not.
    /// </summary>
    public static bool IsHirehubResume(this DbEntity.ClinicianDocument document)
        => document.DocumentType is DocumentTypeConstants.Resume or DocumentTypeConstants.CurriculumVitae
           && document.Content is { Length: > 0 and <= MaxResumeBytes }
           && Path.GetExtension(document.FileName).ToLowerInvariant() is ".pdf" or ".doc" or ".docx";

    public const int MaxResumeBytes = 10 * 1024 * 1024;
}
