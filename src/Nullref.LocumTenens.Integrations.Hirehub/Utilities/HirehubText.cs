using System.Net;
using System.Text.RegularExpressions;

namespace Nullref.LocumTenens.Integrations.Hirehub.Utilities;

/// <summary>Text and time helpers for the mappers. HireHub takes plain text, UTC instants and length-capped strings.</summary>
public static partial class HirehubText
{
    [GeneratedRegex(@"<\s*br\s*/?\s*>|<\s*/\s*(p|div|li|h[1-6])\s*>", RegexOptions.IgnoreCase)]
    private static partial Regex LineBreakTags();

    [GeneratedRegex(@"<[^>]+>")]
    private static partial Regex AnyTag();

    [GeneratedRegex(@"[ \t ]+")]
    private static partial Regex Spaces();

    /// <summary>The value trimmed and cut to <paramref name="max"/> characters, or null when nothing is left.</summary>
    public static string? Clip(string? value, int max)
    {
        var trimmed = value?.Trim();
        if (string.IsNullOrEmpty(trimmed)) return null;
        return trimmed.Length <= max ? trimmed : trimmed[..(max - 1)].TrimEnd() + "…";
    }

    /// <summary>
    /// <paramref name="value"/> with any markup removed and entities decoded, one paragraph per
    /// line. The job board stores plain paragraphs, but nothing stops a stray tag reaching HireHub's
    /// public career site, so it is stripped here.
    /// </summary>
    public static string PlainText(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return string.Empty;
        var text = LineBreakTags().Replace(value, "\n");
        text = AnyTag().Replace(text, string.Empty);
        text = WebUtility.HtmlDecode(text);
        var lines = text.Split('\n').Select(line => Spaces().Replace(line, " ").Trim()).Where(line => line.Length > 0);
        return string.Join("\n", lines);
    }

    /// <summary>A database timestamp as the UTC instant HireHub expects.</summary>
    public static DateTimeOffset ToUtc(DateTime value)
    {
        var utc = value.Kind == DateTimeKind.Local ? value.ToUniversalTime() : DateTime.SpecifyKind(value, DateTimeKind.Utc);
        return new DateTimeOffset(utc);
    }
}
