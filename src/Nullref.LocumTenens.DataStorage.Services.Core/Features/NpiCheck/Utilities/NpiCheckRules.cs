namespace Nullref.LocumTenens.DataStorage.Services.Core.Features.NpiCheck.Utilities;

/// <summary>The rules for when a stored NPI check still applies. Pure, so they are tested without a database.</summary>
public static class NpiCheckRules
{
    /// <summary>A matched result older than this is checked again by the background job.</summary>
    public static readonly TimeSpan RecheckAfter = TimeSpan.FromDays(30);

    /// <summary>A second manual check inside this window returns the stored result without calling the registry.</summary>
    public static readonly TimeSpan Cooldown = TimeSpan.FromMinutes(1);

    /// <summary>A real NPI is exactly ten digits; anything else cannot match and needs no network call.</summary>
    public static bool IsWellFormed(string? npi)
        => npi is { Length: 10 } && npi.All(char.IsAsciiDigit);

    public static bool IsInCooldown(DateTime? checkedAt, DateTime now)
        => checkedAt is { } at && now - at < Cooldown;

    public static bool IsDueForRecheck(NpiCheckStatusConstants status, DateTime? checkedAt, DateTime now)
        => status != NpiCheckStatusConstants.NotChecked && (checkedAt is null || now - checkedAt.Value >= RecheckAfter);

    /// <summary>
    /// Clears a stored result when the NPI or last name it was about changed (case-insensitive, trimmed:
    /// a casing fix does not invalidate a match, but a different name does). Call before saving.
    /// </summary>
    public static void ResetIfIdentityChanged(DbEntity.Clinician entity, string? previousNpi, string? previousLastName)
    {
        var same = string.Equals(Clean(previousNpi), Clean(entity.NpiNumber), StringComparison.OrdinalIgnoreCase)
            && string.Equals(Clean(previousLastName), Clean(entity.LastName), StringComparison.OrdinalIgnoreCase);
        if (same) return;

        entity.NpiCheckStatus = NpiCheckStatusConstants.NotChecked;
        entity.NpiCheckedAt = null;
        entity.NpiRegistrySpecialty = null;
        entity.NpiRegistryState = null;
    }

    private static string Clean(string? value) => (value ?? string.Empty).Trim();
}
