using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using NodaTime;

namespace Nullref.LocumTenens.DataStorage.Services.Core.Features.Analytics.Models;

/// <summary>
/// How many of the facility's postings sit in each publishing state. Every
/// <see cref="JobStatusConstants"/> is returned, zeroes included, so a client renders a fixed set
/// of tiles rather than inventing the list from whatever happened to come back.
/// </summary>
[ReadOnly(true)]
public class AnalyticsJobStatusModel : AbstractValidatableModel, IModel
{
    [Required]
    [EnumDataType(typeof(JobStatusConstants))]
    public JobStatusConstants Status { get; internal set; }

    [Required]
    public int Count { get; internal set; }

    [System.Diagnostics.CodeAnalysis.ExcludeFromCodeCoverage]
    public override string ToString() => $"{Status}: {Count}";
}

/// <summary>
/// One stage of the application funnel. All five stages are returned, zeroes included, for the
/// same reason as above — and there are five, never more: rejection and withdrawal are exits
/// rather than stages, and live on <c>JobApplication</c> as flags. See
/// <see cref="JobApplicationStatusConstants"/>.
/// </summary>
[ReadOnly(true)]
public class AnalyticsFunnelStageModel : AbstractValidatableModel, IModel
{
    [Required]
    [EnumDataType(typeof(JobApplicationStatusConstants))]
    public JobApplicationStatusConstants Status { get; internal set; }

    [Required]
    public int Count { get; internal set; }

    /// <summary>The stage's share of all applications in the window, 0-1.</summary>
    [Required]
    public decimal Share { get; internal set; }

    [System.Diagnostics.CodeAnalysis.ExcludeFromCodeCoverage]
    public override string ToString() => $"{Status}: {Count}";
}

/// <summary>
/// One week of the window. The series is continuous — every week between the window's ends is
/// present, with zeroes where nothing happened — because a line chart that omits a week draws a
/// slope that never happened.
/// </summary>
[ReadOnly(true)]
public class AnalyticsWeekModel : AbstractValidatableModel, IModel
{
    /// <summary>The Monday the week starts on.</summary>
    [Required]
    [LocalDateRange]
    public LocalDate WeekStart { get; internal set; }

    [Required]
    public int Applications { get; internal set; }

    [Required]
    public int Hires { get; internal set; }

    [System.Diagnostics.CodeAnalysis.ExcludeFromCodeCoverage]
    public override string ToString() => $"{WeekStart}: {Applications} applications, {Hires} hires";
}

/// <summary>Where the applications came from — see <see cref="ApplicationSourceConstants"/>.</summary>
[ReadOnly(true)]
public class AnalyticsSourceModel : AbstractValidatableModel, IModel
{
    [Required]
    [EnumDataType(typeof(ApplicationSourceConstants))]
    public ApplicationSourceConstants Source { get; internal set; }

    [Required]
    public int Count { get; internal set; }

    /// <summary>This source's share of all applications in the window, 0-1.</summary>
    [Required]
    public decimal Share { get; internal set; }

    [System.Diagnostics.CodeAnalysis.ExcludeFromCodeCoverage]
    public override string ToString() => $"{Source}: {Count}";
}

/// <summary>A posting and how it did, for the "top jobs by applications" table.</summary>
[ReadOnly(true)]
public class AnalyticsTopJobModel : AbstractValidatableModel, IModel
{
    [Required]
    public Guid JobId { get; internal set; }

    [Required]
    [MaxLength(DbEntity.Job.MaxLengthValues.ReferenceId)]
    public string ReferenceId { get; internal set; }

    [Required]
    [MaxLength(DbEntity.Job.MaxLengthValues.Title)]
    public string Title { get; internal set; }

    [Required]
    [EnumDataType(typeof(JobStatusConstants))]
    public JobStatusConstants Status { get; internal set; }

    [Required]
    public int Applications { get; internal set; }

    [Required]
    public int Hires { get; internal set; }

    [System.Diagnostics.CodeAnalysis.ExcludeFromCodeCoverage]
    public override string ToString() => $"{Title}: {Applications} applications";
}

/// <summary>
/// One row of a per-specialty or per-state breakdown. Both use this shape; <see cref="Abbr"/>
/// carries a state's two-letter code and is empty on a specialty row, which has no abbreviation.
/// </summary>
[ReadOnly(true)]
public class AnalyticsBreakdownModel : AbstractValidatableModel, IModel
{
    [Required]
    public Guid Id { get; internal set; }

    [Required]
    [MaxLength(DbEntity.Specialty.MaxLengthValues.Name)]
    public string Name { get; internal set; }

    [Required]
    [MaxLength(DbEntity.Specialty.MaxLengthValues.Slug)]
    public string Slug { get; internal set; }

    [Required]
    [MaxLength(DbEntity.State.MaxLengthValues.Abbr)]
    public string Abbr { get; internal set; } = string.Empty;

    [Required]
    public int JobsPosted { get; internal set; }

    [Required]
    public int JobsFilled { get; internal set; }

    [Required]
    public int Applications { get; internal set; }

    [Required]
    public int Hires { get; internal set; }

    /// <summary>Filled over posted for this row, 0-1. Zero when nothing was posted.</summary>
    [Required]
    public decimal FillRate { get; internal set; }

    [System.Diagnostics.CodeAnalysis.ExcludeFromCodeCoverage]
    public override string ToString() => $"{Name}: {Applications} applications, {Hires} hires";
}

/// <summary>
/// How far applications get once a facility starts working them: interviews, offers, and the two
/// conversion rates a recruiting director actually asks about.
/// </summary>
/// <remarks>
/// Every figure here reads the <c>Interview</c> and <c>Offer</c> tables directly and degrades to
/// zero when there are no rows. A facility that has not used either feature yet gets a block of
/// zeroes rather than an error — "we have run no interviews" is a true and useful answer, and an
/// exception would take the other two thirds of the report down with it.
/// </remarks>
[ReadOnly(true)]
public class AnalyticsConversionModel : AbstractValidatableModel, IModel
{
    /// <summary>Distinct applications in the window with at least one interview round on them.</summary>
    [Required]
    public int ApplicationsInterviewed { get; internal set; }

    /// <summary>Interview rounds created in the window. Higher than the line above when rounds repeat.</summary>
    [Required]
    public int InterviewsScheduled { get; internal set; }

    [Required]
    public int InterviewsCompleted { get; internal set; }

    /// <summary>Distinct applications in the window that have had an offer extended on them.</summary>
    [Required]
    public int ApplicationsOffered { get; internal set; }

    [Required]
    public int OffersExtended { get; internal set; }

    [Required]
    public int OffersAccepted { get; internal set; }

    [Required]
    public int OffersDeclined { get; internal set; }

    /// <summary><see cref="ApplicationsInterviewed"/> over all applications in the window, 0-1.</summary>
    [Required]
    [DisplayName("Application To Interview Rate")]
    public decimal ApplicationToInterviewRate { get; internal set; }

    /// <summary><see cref="ApplicationsOffered"/> over <see cref="ApplicationsInterviewed"/>, 0-1.</summary>
    [Required]
    [DisplayName("Interview To Offer Rate")]
    public decimal InterviewToOfferRate { get; internal set; }

    /// <summary><see cref="OffersAccepted"/> over <see cref="OffersExtended"/>, 0-1.</summary>
    [Required]
    [DisplayName("Offer Acceptance Rate")]
    public decimal OfferAcceptanceRate { get; internal set; }

    [System.Diagnostics.CodeAnalysis.ExcludeFromCodeCoverage]
    public override string ToString() => $"{InterviewsScheduled} interviews, {OffersExtended} offers";
}
