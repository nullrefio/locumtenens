namespace Nullref.LocumTenens.Infrastructure;

/// <summary>
/// The single definition of how a taxonomy name becomes a URL segment.
/// </summary>
/// <remarks>
/// This lives in Infrastructure rather than the service layer because three separate things have
/// to agree on it exactly or the SEO landing pages 404: <c>MockDataSeeder</c> writes the slugs
/// into <c>specialty.slug</c>/<c>discipline.slug</c>/<c>state.slug</c>, the resolvers in
/// <c>Services.Core</c> look a route segment back up against those columns, and the website
/// builds its own hrefs. A specialty named "Allergy/Immunology" has to become
/// <c>allergy-immunology</c> in all three places.
/// </remarks>
public static class SeoSlug
{
    private const string JobsSuffix = "-jobs";

    /// <summary>
    /// Lower-cases, expands <c>&amp;</c> and <c>+</c> to words, and collapses everything that is
    /// not a letter or digit into single hyphens.
    /// </summary>
    public static string From(string name)
    {
        if (string.IsNullOrWhiteSpace(name)) return string.Empty;

        var expanded = name
            .Replace("&", " and ")
            .Replace("+", " plus ")
            .ToLowerInvariant();

        var builder = new System.Text.StringBuilder(expanded.Length);
        var lastWasHyphen = true;
        foreach (var character in expanded)
        {
            if (char.IsAsciiLetterOrDigit(character))
            {
                builder.Append(character);
                lastWasHyphen = false;
            }
            else if (!lastWasHyphen)
            {
                builder.Append('-');
                lastWasHyphen = true;
            }
        }

        return builder.ToString().Trim('-');
    }

    /// <summary>
    /// Strips the public <c>-jobs</c> suffix so <c>/allergy-jobs</c> resolves against the stored
    /// slug <c>allergy</c>. Idempotent — a segment that never carried the suffix is returned as is.
    /// </summary>
    public static string StripJobsSuffix(this string slug)
        => slug.EndsWith(JobsSuffix, StringComparison.OrdinalIgnoreCase)
            ? slug[..^JobsSuffix.Length]
            : slug;

    /// <summary>The public form of a stored slug: <c>allergy</c> becomes <c>allergy-jobs</c>.</summary>
    public static string WithJobsSuffix(this string slug)
        => slug.EndsWith(JobsSuffix, StringComparison.OrdinalIgnoreCase) ? slug : slug + JobsSuffix;
}
