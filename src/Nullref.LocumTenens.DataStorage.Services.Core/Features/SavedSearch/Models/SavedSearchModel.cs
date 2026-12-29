using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using NodaTime;

namespace Nullref.LocumTenens.DataStorage.Services.Core.Features.SavedSearch.Models;

[ReadOnly(true)]
public class SavedSearchModel : AbstractValidatableModel, IModel
{
    [Required]
    public Guid SavedSearchId { get; internal set; }

    [Required]
    [MaxLength(DbEntity.SavedSearch.MaxLengthValues.Name)]
    public string Name { get; internal set; }

    /// <summary>The serialized criteria, handed back verbatim so the client can re-run the search.</summary>
    [Required]
    [MaxLength(ModelMaxLengthValues.UnboundedText)]
    public string QueryJson { get; internal set; }

    [Required]
    public bool AlertsEnabled { get; internal set; }

    [LocalDateTimeRange]
    public LocalDateTime? LastRunTimestamp { get; internal set; }

    /// <summary>
    /// Matching jobs posted since this search was last <i>looked at</i> — the badge on the saved
    /// search row. Computed per request rather than stored, so it is never stale.
    /// </summary>
    [Required]
    public int NewMatchCount { get; internal set; }

    [System.Diagnostics.CodeAnalysis.ExcludeFromCodeCoverage]
    public override string ToString() => Name;
}
