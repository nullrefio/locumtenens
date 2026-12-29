namespace Nullref.LocumTenens.Domain.Types;

/// <summary>
/// What a <see cref="FacilityUser"/> may do inside their facility's account. Stored as its
/// underlying <c>int</c>, so the numeric values are contractual — append, never renumber.
/// </summary>
/// <remarks>
/// <para>
/// The service layer is the enforcement point, not the clients: <see cref="Admin"/> may manage
/// seats and facility details, <see cref="Admin"/>/<see cref="Recruiter"/>/
/// <see cref="HiringManager"/> may write jobs and move applications, and <see cref="Viewer"/> is
/// read-only. A UI that hides a button is a courtesy; the API refusing the write is the rule.
/// </para>
/// <para>
/// Seat roles are deliberately <b>not</b> in the bearer token. The token carries only the two
/// account roles (<c>clinician</c> and <c>facility</c>), because the question a seat role answers
/// is about the row being written rather than the route being called — and a role baked into a
/// token issued an hour ago is a role that survives being revoked.
/// </para>
/// </remarks>
public enum FacilityUserRoleConstants
{
    /// <summary>Full control, including inviting and deactivating other seats.</summary>
    Admin = 0,

    /// <summary>Writes jobs and moves applications. The default for a new seat.</summary>
    Recruiter = 1,

    /// <summary>Writes jobs and moves applications, but never manages seats.</summary>
    HiringManager = 2,

    /// <summary>Read-only.</summary>
    Viewer = 3,
}
