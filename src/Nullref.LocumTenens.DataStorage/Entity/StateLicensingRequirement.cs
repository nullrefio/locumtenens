namespace Nullref.LocumTenens.DataStorage.Entity;

/// <summary>
/// What it takes to get a license in one <see cref="State"/> for one <see cref="Discipline"/>:
/// board, fee, typical processing time and the usual extras. Curated reference data (License
/// Planner), unique on (state, discipline).
/// </summary>
/// <remarks>
/// Blank stays null. The page omits a missing fee or time rather than guessing, and a missing
/// row means "see the board" — never a fee of zero.
/// </remarks>
public class StateLicensingRequirement : AuditableEntityBase
{
    public readonly struct MaxLengthValues
    {
        public const int BoardName = 200;
        public const int Url = 500;
        public const int Notes = 1000;
    }

    [PrimaryKeyExtended(clustered: false)]
    public Guid Id { get; internal set; } = Guid.NewGuid();

    [Required]
    [Indexed]
    public Guid StateId { get; set; }

    [Required]
    [Indexed]
    public Guid DisciplineId { get; set; }

    [Required]
    [MaxLength(MaxLengthValues.BoardName)]
    public string BoardName { get; set; }

    [Required]
    [MaxLength(MaxLengthValues.Url)]
    public string BoardUrl { get; set; }

    public decimal? ApplicationFeeUsd { get; set; }

    /// <summary>Low end of the typical published processing time, in days.</summary>
    public int? TypicalProcessingDaysLow { get; set; }

    /// <summary>High end of the typical published processing time, in days.</summary>
    public int? TypicalProcessingDaysHigh { get; set; }

    public bool? TemporaryLicenseAvailable { get; set; }

    public bool? RequiresJurisprudenceExam { get; set; }

    public bool? RequiresFingerprints { get; set; }

    [MaxLength(MaxLengthValues.Notes)]
    public string? Notes { get; set; }

    [Required]
    [MaxLength(MaxLengthValues.Url)]
    public string SourceUrl { get; set; }

    [Required]
    public DateTime AsOfDate { get; set; }

    // Navigation properties
    public virtual State State { get; set; }
    public virtual Discipline Discipline { get; set; }
}
