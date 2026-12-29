using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using NodaTime;

namespace Nullref.LocumTenens.DataStorage.Services.Core.Features.NpiCheck.Models;

/// <summary>
/// What the NPI registry last said about the signed-in clinician's NPI number and last name, as
/// the clinician sees it. A facility never receives this model — it sees only
/// <see cref="Status"/> on an applicant card, and <see cref="IsExcluded"/> is never stored.
/// </summary>
[ReadOnly(true)]
public class NpiCheckModel : AbstractValidatableModel, IModel
{
    [Required]
    [EnumDataType(typeof(NpiCheckStatusConstants))]
    public NpiCheckStatusConstants Status { get; internal set; }

    /// <summary>When the registry last answered; null while the status is NotChecked.</summary>
    [LocalDateTimeRange]
    public LocalDateTime? CheckedTimestamp { get; internal set; }

    /// <summary>
    /// False when this request tried to reach the registry and could not. The status above is then
    /// whatever it was before — an outage is never recorded as a mismatch.
    /// </summary>
    [Required]
    public bool RegistryReachable { get; internal set; } = true;

    /// <summary>
    /// The registry's exclusion flag from the check that just ran. Null when this response did not
    /// come from a live check (a stored result, a cooldown hit, an outage). Not persisted.
    /// </summary>
    public bool? IsExcluded { get; internal set; }

    /// <summary>The practice state the registry reports for a matched NPI (two letters), if known.</summary>
    [MaxLength(DbEntity.Clinician.MaxLengthValues.NpiRegistryState)]
    public string? RegistryState { get; internal set; }

    /// <summary>The registry's specialty for a matched NPI, if known. Display only.</summary>
    [MaxLength(DbEntity.Clinician.MaxLengthValues.NpiRegistrySpecialty)]
    public string? RegistrySpecialty { get; internal set; }
}
