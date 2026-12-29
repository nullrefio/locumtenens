using System.ComponentModel.DataAnnotations;
using NodaTime;

namespace Nullref.LocumTenens.DataStorage.Services.Core.Features.RateBenchmark.Models;

/// <summary>Where (and optionally when) to look up the federal per diem.</summary>
public class PerDiemQueryModel : IValidatableObject, IModel
{
    [Required]
    [MaxLength(DbEntity.State.MaxLengthValues.Slug)]
    [AutoTrim]
    public string StateSlug { get; set; }

    /// <summary>A city or county; matched against the places GSA names. Left out, the state's standard rate applies.</summary>
    [MaxLength(DbEntity.Job.MaxLengthValues.City)]
    [AutoTrim]
    public string? City { get; set; }

    /// <summary>The date the rate is wanted for, since some places have seasonal rates. Defaults to today.</summary>
    [LocalDateRange]
    public LocalDate? OnDate { get; set; }

    IEnumerable<ValidationResult> IValidatableObject.Validate(ValidationContext validationContext) => [];
}
