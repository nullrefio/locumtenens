using System.ComponentModel.DataAnnotations;
using NodaTime;

namespace Nullref.LocumTenens.DataStorage.Services.Core.Features.Analytics.Models;

/// <summary>
/// The window and the slice a facility wants its hiring numbers for. There is no facility
/// parameter — it comes from the caller's bearer token, like every other facility-side read, so
/// the filters here can only ever narrow the caller's own postings.
/// </summary>
/// <remarks>
/// <see cref="From"/> and <see cref="To"/> are <see cref="LocalDate"/> rather than the
/// <c>LocalDateTime</c> the job filters use, because a report window is a pair of calendar days and
/// nobody asks for their hiring numbers "since 14:32". The bound that reaches the database is
/// derived here, and <see cref="ResolvedTo"/> covers the whole of its day rather than its midnight,
/// which is what an inclusive date bound means to the person who typed it.
/// </remarks>
public class AnalyticsQueryModel : IValidatableObject, IModel
{
    /// <summary>How far back the window runs when the caller does not say.</summary>
    public const int DefaultWindowDays = 90;

    /// <summary>The longest window the report will build, in days. Two years of weekly buckets.</summary>
    public const int MaxWindowDays = 730;

    public const int DefaultTopCount = 5;
    public const int MaxTopCount = 25;

    /// <summary>Inclusive start of the window. Defaults to <see cref="DefaultWindowDays"/> ago.</summary>
    [LocalDateRange]
    public LocalDate? From { get; set; }

    /// <summary>Inclusive end of the window. Defaults to today.</summary>
    [LocalDateRange]
    public LocalDate? To { get; set; }

    public List<Guid>? DisciplineFilter { get; set; }
    public List<Guid>? SpecialtyFilter { get; set; }
    public List<Guid>? StateFilter { get; set; }
    public List<Guid>? JobFilter { get; set; }

    /// <summary>How many rows the top-jobs, top-specialties and top-states tables each return.</summary>
    [Range(1, MaxTopCount)]
    [Required]
    public int TopCount { get; set; } = DefaultTopCount;

    /// <summary>Today in UTC — the calendar date <see cref="From"/> and <see cref="To"/> default against.</summary>
    private static LocalDate UtcToday => LocalDate.FromDateTime(DateTime.UtcNow);

    /// <summary>Midnight UTC of the window's first day.</summary>
    internal DateTime ResolvedFrom => AsUtc((From ?? UtcToday.PlusDays(-DefaultWindowDays)).AtMidnight().ToDateTime());

    /// <summary>
    /// The last instant of the window's final day, in UTC. A calendar-date bound is inclusive of
    /// the whole day — a report asked for "up to the 30th" that stopped at the 30th's midnight
    /// would silently lose a day of applications.
    /// </summary>
    internal DateTime ResolvedTo => AsUtc((To ?? UtcToday).PlusDays(1).AtMidnight().PlusTicks(-1).ToDateTime());

    /// <summary>
    /// A bound the report can compare against a stored timestamp. A value with no offset is read as
    /// UTC rather than as the server's local time — the same window must not mean a different
    /// instant depending on where the process happens to run.
    /// </summary>
    private static DateTime AsUtc(DateTime value)
        => value.Kind == DateTimeKind.Unspecified
            ? DateTime.SpecifyKind(value, DateTimeKind.Utc)
            : value.ToUniversalTime();

    IEnumerable<ValidationResult> IValidatableObject.Validate(ValidationContext validationContext)
    {
        if (From is not null && To is not null && To < From)
        {
            yield return new ValidationResult(
                "The end of the window cannot be before its start.",
                [nameof(To)]);
        }

        if (From is not null && To is not null && Period.DaysBetween(From.Value, To.Value) > MaxWindowDays)
        {
            yield return new ValidationResult(
                $"The window cannot be longer than {MaxWindowDays} days.",
                [nameof(From), nameof(To)]);
        }
    }
}
