using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using NodaTime;

namespace Nullref.LocumTenens.DataStorage.Services.Core.Features.Analytics.Models;

/// <summary>
/// Everything the facility's hiring report renders, for one facility over one window, in one
/// response.
/// </summary>
/// <remarks>
/// It is one call rather than nine for the same reason a dashboard is one call: every number here
/// is cut from the same two sets of rows — the facility's postings and the applications on them —
/// and nine endpoints would read them nine times and still disagree at the edges of the window.
/// </remarks>
[ReadOnly(true)]
public class HiringAnalyticsModel : AbstractValidatableModel, IModel
{
    [Required]
    public Guid FacilityId { get; internal set; }

    [Required]
    [MaxLength(DbEntity.Facility.MaxLengthValues.Name)]
    public string Facility { get; internal set; }

    /// <summary>The window actually reported on, which is the requested one clamped — see the service.</summary>
    [Required]
    [LocalDateRange]
    public LocalDate From { get; internal set; }

    [Required]
    [LocalDateRange]
    public LocalDate To { get; internal set; }

    /// <summary>Postings whose <c>PostedDate</c> falls in the window, drafts excluded.</summary>
    [Required]
    public int JobsPosted { get; internal set; }

    /// <summary>Of those, the ones now <see cref="JobStatusConstants.Filled"/>.</summary>
    [Required]
    public int JobsFilled { get; internal set; }

    /// <summary><see cref="JobsFilled"/> over <see cref="JobsPosted"/>, 0-1.</summary>
    [Required]
    public decimal FillRate { get; internal set; }

    [Required]
    public int TotalApplications { get; internal set; }

    [Required]
    public int TotalHires { get; internal set; }

    /// <summary>
    /// Every posting in the window by publishing state, drafts included — unlike
    /// <see cref="JobsPosted"/>, this is a picture of the facility's whole board rather than of
    /// what reached a clinician.
    /// </summary>
    [Required]
    public List<AnalyticsJobStatusModel> JobsByStatus { get; internal set; } = [];

    [Required]
    public List<AnalyticsFunnelStageModel> Funnel { get; internal set; } = [];

    [Required]
    public List<AnalyticsWeekModel> PerWeek { get; internal set; } = [];

    /// <summary>
    /// Median days from <c>Job.PostedDate</c> to <c>Job.FilledDate</c>. Null when nothing was
    /// filled in the window — a zero would read as "filled the same day".
    /// </summary>
    [DisplayName("Median Time To Fill (days)")]
    public decimal? MedianTimeToFillDays { get; internal set; }

    [DisplayName("Mean Time To Fill (days)")]
    public decimal? MeanTimeToFillDays { get; internal set; }

    /// <summary>
    /// Median hours from an application arriving to a facility user first opening it. Null when
    /// nothing in the window has been opened yet.
    /// </summary>
    [DisplayName("Median Time To First Response (hours)")]
    public decimal? MedianTimeToFirstResponseHours { get; internal set; }

    [DisplayName("Mean Time To First Response (hours)")]
    public decimal? MeanTimeToFirstResponseHours { get; internal set; }

    [Required]
    public List<AnalyticsSourceModel> SourceMix { get; internal set; } = [];

    [Required]
    public List<AnalyticsTopJobModel> TopJobs { get; internal set; } = [];

    [Required]
    public List<AnalyticsBreakdownModel> TopSpecialties { get; internal set; } = [];

    [Required]
    public List<AnalyticsBreakdownModel> TopStates { get; internal set; } = [];

    [Required]
    public AnalyticsConversionModel Conversion { get; internal set; } = new();

    [System.Diagnostics.CodeAnalysis.ExcludeFromCodeCoverage]
    public override string ToString() => $"{Facility}: {TotalApplications} applications, {TotalHires} hires";
}
