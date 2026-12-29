namespace Nullref.LocumTenens.Integrations.Hirehub.Utilities;

/// <summary>
/// <c>FacilityUser</c> (a site seat) to HireHub's staff user. HireHub's user is a name, an email, a
/// phone number and a title; the seat's facility rides along in the title so a recruiter reading
/// HireHub can tell whose seat it is. The password hash, the seat <see cref="DbEntity.FacilityUser.Role"/>,
/// the address and every other account field stay here.
/// </summary>
/// <remarks>
/// No <c>ExternalRoles</c> are sent: HireHub only accepts role keys that an administrator has
/// mapped on the integration client (422 <c>role_not_mapped</c> otherwise), and leaving the list out
/// gives the user the client's default role. Mapping the four seat roles is a HireHub-side
/// decision, not something to guess at here.
/// </remarks>
public static class UserExtensions
{
    public const int MaxName = 100;
    public const int MaxEmail = 300;
    public const int MaxPhone = 40;
    public const int MaxTitle = 150;

    public static IQueryable<DbEntity.FacilityUser> WithHirehubIncludes(this IQueryable<DbEntity.FacilityUser> query)
        => query.Include(x => x.Facility);

    /// <summary>The mobile number when there is one, else the office number.</summary>
    public static string? ToHirehubPhone(this DbEntity.FacilityUser user)
        => HirehubText.Clip(string.IsNullOrWhiteSpace(user.PhoneMobile) ? user.PhoneOffice : user.PhoneMobile, MaxPhone);

    /// <summary>
    /// "Director of Locums - Sunrise Medical Center", or just the facility when the seat has no job title.
    /// The facility is dropped before the title is when the pair would not fit.
    /// </summary>
    public static string? ToHirehubTitle(this DbEntity.FacilityUser user)
    {
        var facility = user.Facility?.Name;
        var jobTitle = string.IsNullOrWhiteSpace(user.JobTitle) ? null : user.JobTitle.Trim();

        if (jobTitle is null) return HirehubText.Clip(facility, MaxTitle);
        if (string.IsNullOrWhiteSpace(facility)) return HirehubText.Clip(jobTitle, MaxTitle);

        var combined = $"{jobTitle} - {facility.Trim()}";
        return combined.Length <= MaxTitle ? combined : HirehubText.Clip(jobTitle, MaxTitle);
    }

    public static DateTime SourceUpdated(this DbEntity.FacilityUser user) => JobExtensions.Latest(user.ModifiedTimestamp, user.CreatedTimestamp);

    /// <summary>
    /// Whether HireHub should hold this seat as an <i>active</i> user. A seat that was invited and
    /// has not yet chosen a password (<see cref="DbEntity.FacilityUser.IsActive"/> false, never signed
    /// in) is not sent at all: pushing it would make HireHub create an account and email the person
    /// a second set-password link for an invitation they have not answered.
    /// </summary>
    public static bool IsPendingInvitation(this DbEntity.FacilityUser user)
        => !user.IsActive && user.LastLoginTimestamp is null;

    /// <summary>The seat as one item of HireHub's <c>POST /users:batch</c>.</summary>
    public static BatchIntegrationUserItemModel ToHirehubModel(this DbEntity.FacilityUser user) => new()
    {
        ExternalId = HirehubExternalId.For(user.Id),
        Email = HirehubText.Clip(user.Email.Trim().ToLowerInvariant(), MaxEmail) ?? string.Empty,
        FirstName = HirehubText.Clip(user.FirstName, MaxName) ?? string.Empty,
        LastName = HirehubText.Clip(user.LastName, MaxName) ?? string.Empty,
        Phone = user.ToHirehubPhone(),
        Title = user.ToHirehubTitle(),
        IsActive = true,
        SourceUpdatedAt = HirehubText.ToUtc(user.SourceUpdated()),
    };
}
