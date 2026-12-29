namespace Nullref.LocumTenens.Domain.Types;

/// <summary>
/// The result types the license planner computes for a state, best first. Computed, never stored
/// in a table; the numeric values are still contractual because the API returns them.
/// </summary>
public enum LicensePathConstants
{
    /// <summary>An active, unexpired license in that state for that discipline.</summary>
    AlreadyLicensed = 0,

    /// <summary>A multistate compact license held in a member home state covers the target.</summary>
    CoveredByMultistate = 1,

    /// <summary>A privilege-to-practise compact where home and target are both issuing members.</summary>
    CompactPrivilege = 2,

    /// <summary>An expedited-license compact (IMLC): a faster route, still a separate license.</summary>
    CompactExpedited = 3,

    /// <summary>None of the above: apply to the state board directly.</summary>
    StandardApplication = 4,

    /// <summary>The discipline is not licensed there, or there is no data.</summary>
    NotAvailable = 5
}
