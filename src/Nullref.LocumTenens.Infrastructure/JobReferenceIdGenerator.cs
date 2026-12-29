namespace Nullref.LocumTenens.Infrastructure;

/// <summary>
/// Generates the human-facing <c>Job.ReferenceId</c> value — the number a clinician quotes on the
/// phone and the last segment of every job detail URL (<c>/allergy-jobs/dnp/arkansas/job-4K9QXTA2</c>).
/// Shared by <c>Services.Core</c>'s <c>JobService.Create</c> (real job creation, via
/// <see cref="Generate()"/>) and <c>Nullref.LocumTenens.MockData</c>'s seeder (demo job creation, via
/// <see cref="Generate(Func{double})"/> so seeded jobs stay reproducible) so both paths produce ids
/// the same way.
/// </summary>
public static class JobReferenceIdGenerator
{
    private const string Alphabet = "ABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789";
    private const int Length = 8;

    /// <summary>
    /// Returns a random 8-character reference id drawn from <c>[A-Z0-9]</c> (36 symbols,
    /// 36^8 ≈ 2.8 trillion combinations) using the process-wide RNG. Purely random - callers
    /// do not check the database for collisions, as the odds of a clash are negligible at
    /// this application's scale.
    /// </summary>
    public static string Generate() => Generate(Random.Shared.NextDouble);

    /// <summary>
    /// Same as <see cref="Generate()"/> but draws from a caller-supplied uniform <c>[0, 1)</c>
    /// source instead of the process RNG - e.g. <c>MockDataSeeder</c>'s seeded mulberry32
    /// generator - so callers that need a reproducible data set can keep reference ids
    /// reproducible too.
    /// </summary>
    public static string Generate(Func<double> rng)
    {
        Span<char> buffer = stackalloc char[Length];
        for (var i = 0; i < buffer.Length; i++)
        {
            var index = Math.Min(Alphabet.Length - 1, (int)Math.Floor(rng() * Alphabet.Length));
            buffer[i] = Alphabet[index];
        }

        return new string(buffer);
    }

    /// <summary>
    /// Strips the <c>job-</c> prefix the public URLs carry (<c>/…/job-4K9QXTA2</c>) so a route
    /// segment can be looked up against the stored value directly.
    /// </summary>
    public static string Normalize(string referenceId)
    {
        const string prefix = "job-";
        return referenceId.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)
            ? referenceId[prefix.Length..]
            : referenceId;
    }
}
