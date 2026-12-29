namespace Nullref.LocumTenens.DataStorage.Entity;

/// <summary>
/// A named set of job-search criteria a <see cref="Clinician"/> keeps, optionally with alerts on.
/// </summary>
/// <remarks>
/// <see cref="QueryJson"/> holds a serialized <c>JobListQueryModel</c> rather than a column per
/// filter. That is a deliberate trade: the filter surface is already twenty-odd fields and will
/// keep growing, and every addition would otherwise be a migration plus a mapping change here. The
/// cost is that the criteria are not queryable in SQL — nothing needs them to be, because a saved
/// search is always run <i>for one clinician</i> through the ordinary job query rather than joined
/// against.
/// </remarks>
public class SavedSearch : AuditableEntityBase
{
    public readonly struct MaxLengthValues
    {
        public const int Name = 100;
    }

    [PrimaryKeyExtended(clustered: false)]
    public Guid Id { get; internal set; } = Guid.NewGuid();

    [Required]
    [Indexed]
    public Guid ClinicianId { get; set; }

    [Required]
    [MaxLength(MaxLengthValues.Name)]
    public string Name { get; set; }

    [Required]
    [MaxLengthUnbounded]
    public string QueryJson { get; set; }

    [Required]
    public bool AlertsEnabled { get; set; } = true;

    /// <summary>When the alert sweep last evaluated this search.</summary>
    public DateTime? LastRunTimestamp { get; set; }

    /// <summary>
    /// The newest <c>Job.PostedDate</c> this search had already matched when it was last run.
    /// "New since you last looked" compares against this, not against
    /// <see cref="LastRunTimestamp"/> — a job posted while a sweep was mid-flight would otherwise
    /// be skipped forever.
    /// </summary>
    public DateTime? LastMatchTimestamp { get; set; }

    // Navigation properties
    public virtual Clinician Clinician { get; set; }
}
