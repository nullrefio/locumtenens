using Nullref.LocumTenens.DataStorage.Services.Core.Features.Analytics.Models;

namespace Nullref.LocumTenens.DataStorage.Services.Core.Features.Analytics.Utilities;

public static class Extensions
{
    public static AnalyticsJobStatusModel ToJobStatusModel(this JobStatusConstants item, int count)
        => new() { Status = item, Count = count };

    public static AnalyticsFunnelStageModel ToFunnelModel(this JobApplicationStatusConstants item, int count, int total)
        => new() { Status = item, Count = count, Share = Share(count, total) };

    public static AnalyticsSourceModel ToSourceModel(this ApplicationSourceConstants item, int count, int total)
        => new() { Source = item, Count = count, Share = Share(count, total) };

    public static AnalyticsBreakdownModel ToBreakdownModel(
        this DbEntity.Specialty item, int jobsPosted, int jobsFilled, int applications, int hires)
    {
        return new AnalyticsBreakdownModel
        {
            Id = item.Id,
            Name = item.Name,
            Slug = item.Slug,
            Abbr = string.Empty,
            JobsPosted = jobsPosted,
            JobsFilled = jobsFilled,
            Applications = applications,
            Hires = hires,
            FillRate = Share(jobsFilled, jobsPosted),
        };
    }

    public static AnalyticsBreakdownModel ToBreakdownModel(
        this DbEntity.State item, int jobsPosted, int jobsFilled, int applications, int hires)
    {
        return new AnalyticsBreakdownModel
        {
            Id = item.Id,
            Name = item.Name,
            Slug = item.Slug,
            Abbr = item.Abbr,
            JobsPosted = jobsPosted,
            JobsFilled = jobsFilled,
            Applications = applications,
            Hires = hires,
            FillRate = Share(jobsFilled, jobsPosted),
        };
    }

    /// <summary>A part over a whole, rounded to four places, and zero rather than a divide by zero.</summary>
    public static decimal Share(int part, int whole)
        => whole <= 0 ? 0m : Math.Round((decimal)part / whole, 4);

    /// <summary>
    /// The middle value, rounded to two places. Null for an empty set: the median of nothing is not
    /// zero, and a zero here would be read as "filled the same day".
    /// </summary>
    public static decimal? Median(this List<double> values)
    {
        if (values.Count == 0) return null;

        var sorted = values.OrderBy(x => x).ToList();
        var middle = sorted.Count / 2;
        var value = sorted.Count % 2 == 1
            ? sorted[middle]
            : (sorted[middle - 1] + sorted[middle]) / 2d;

        return Math.Round((decimal)value, 2);
    }

    /// <summary>The arithmetic mean, rounded to two places, or null for an empty set.</summary>
    public static decimal? Mean(this List<double> values)
        => values.Count == 0 ? null : Math.Round((decimal)values.Average(), 2);

    /// <summary>
    /// The Monday of the week a timestamp falls in, so every bucket in the series lines up.
    /// <c>DayOfWeek</c> is Sunday-based, hence the shift.
    /// </summary>
    public static DateTime ToWeekStart(this DateTime item)
        => item.Date.AddDays(-(((int)item.Date.DayOfWeek + 6) % 7));
}
