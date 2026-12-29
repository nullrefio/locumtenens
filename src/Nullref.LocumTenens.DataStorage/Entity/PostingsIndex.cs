namespace Nullref.LocumTenens.DataStorage.Entity;

/// <summary>
/// The Indeed Hiring Lab job postings index for one sector of the US economy on one day, sampled a
/// week apart. The index is 100 on 1 February 2020. It counts postings on Indeed, nationally; it is
/// not hires, and it is not this site's postings.
/// </summary>
/// <remarks>Licence: CC BY 4.0. Every page that shows it must credit Indeed Hiring Lab.</remarks>
public class PostingsIndex : AuditableEntityBase
{
    public readonly struct MaxLengthValues
    {
        public const int Sector = 60;
        public const int Series = 10;
    }

    [PrimaryKeyExtended(clustered: false)]
    public Guid Id { get; internal set; } = Guid.NewGuid();

    /// <summary>Indeed's sector name, for example "Nursing" or "Physicians &amp; Surgeons".</summary>
    [Required]
    [MaxLength(MaxLengthValues.Sector)]
    public string Sector { get; set; }

    /// <summary><c>total</c> (all postings) today; Indeed also publishes <c>new</c>.</summary>
    [Required]
    [MaxLength(MaxLengthValues.Series)]
    public string Series { get; set; }

    /// <summary>The day (UTC, no time part).</summary>
    [Required]
    public DateTime Date { get; set; }

    [Required]
    public decimal IndexValue { get; set; }
}
