using System.ComponentModel;
using System.ComponentModel.DataAnnotations;

namespace Nullref.LocumTenens.DataStorage.Services.Core.Features.Clinician.Models;

/// <summary>
/// How complete the calling clinician's profile is, and exactly what is still missing.
/// </summary>
/// <remarks>
/// <para>
/// <b>Computed, never stored.</b> It lives on the server so every surface quotes the same number —
/// a percentage computed in two places is a percentage that disagrees with itself — and it is
/// recomputed on every read, so it can never drift out of step with the fields it counts.
/// </para>
/// <para>
/// It returns the <b>named</b> gaps and not only a total. A meter that says "62%" tells a
/// clinician nothing they can act on; one that says "62%, and the twenty points you are missing
/// are a verified license" tells them what to do next. <see cref="Gaps"/> is ordered heaviest
/// first for exactly that reason, so the first entry is always the one worth doing.
/// </para>
/// <para>
/// The checks are <b>weighted</b> rather than equal. Ten equal checks make a mobile number worth
/// as much as a verified state license, which is not how a facility reads an applicant and not how
/// a locums placement fails — see <c>ProfileCompleteness</c> for what each weight is and why.
/// </para>
/// </remarks>
[ReadOnly(true)]
public class ProfileCompletenessModel : AbstractValidatableModel, IModel
{
    /// <summary>0-100: <see cref="EarnedWeight"/> over <see cref="TotalWeight"/>, rounded.</summary>
    [Required]
    [Range(0, 100)]
    public int Percent { get; internal set; }

    [Required]
    public int EarnedWeight { get; internal set; }

    /// <summary>Always 100 as the checks are currently weighted, but read it rather than assuming it.</summary>
    [Required]
    public int TotalWeight { get; internal set; }

    [Required]
    public int CompletedCount { get; internal set; }

    [Required]
    public int TotalCount { get; internal set; }

    /// <summary>What is still missing, heaviest first — so <c>Gaps[0]</c> is the next thing to do.</summary>
    [Required]
    public List<ProfileGapModel> Gaps { get; internal set; } = [];

    [System.Diagnostics.CodeAnalysis.ExcludeFromCodeCoverage]
    public override string ToString() => $"{Percent}% ({CompletedCount}/{TotalCount})";
}

/// <summary>
/// One unmet check, with what it is worth.
/// </summary>
/// <remarks>
/// The weight travels with the label because the UI needs it: without it, a nudge can only list
/// gaps alphabetically or in whatever order the server happened to build them, and the clinician
/// cannot tell that chasing one verified license is worth four times filling in a phone number.
/// <c>ClinicianModel.ProfileGaps</c> carries <c>Gaps.Select(x =&gt; x.Label)</c> — the same list,
/// flattened for the dashboard's one-line nudge.
/// </remarks>
[ReadOnly(true)]
public class ProfileGapModel : AbstractValidatableModel, IModel
{
    /// <summary>Caps for values this model composes rather than copies from a column.</summary>
    public readonly struct MaxLengthValues
    {
        public const int Label = 100;
    }

    [Required]
    [MaxLength(MaxLengthValues.Label)]
    public string Label { get; internal set; }

    /// <summary>Percentage points this check is worth, out of <c>ProfileCompletenessModel.TotalWeight</c>.</summary>
    [Required]
    public int Weight { get; internal set; }

    [System.Diagnostics.CodeAnalysis.ExcludeFromCodeCoverage]
    public override string ToString() => $"{Label} (+{Weight})";
}
