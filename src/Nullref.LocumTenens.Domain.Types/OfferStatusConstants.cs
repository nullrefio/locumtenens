namespace Nullref.LocumTenens.Domain.Types;

/// <summary>
/// Where an <see cref="Offer"/> has got to. Stored as its underlying <c>int</c>, so the numeric
/// values are contractual — append, never renumber.
/// </summary>
/// <remarks>
/// <see cref="Expired"/> is a real stored state, but an offer past its <see cref="Offer.ExpiresOn"/>
/// reads as expired whether or not anything has written the column — <c>OfferService</c> computes
/// it rather than depending on a sweeper having run. There is no scheduler in this solution (see
/// <c>Services.Core/AGENTS.md</c>), so a status that only a background job could maintain would be
/// a status that is wrong most of the time.
/// </remarks>
public enum OfferStatusConstants
{
    /// <summary>Being prepared by the facility. The clinician cannot see it.</summary>
    Draft = 0,

    /// <summary>Out with the clinician — see <see cref="Offer.ExtendedTimestamp"/>.</summary>
    Extended = 1,

    /// <summary>Accepted. Moves the application to <see cref="JobApplicationStatusConstants.Hired"/>.</summary>
    Accepted = 2,

    /// <summary>Turned down by the clinician.</summary>
    Declined = 3,

    /// <summary>Pulled by the facility after being extended.</summary>
    Rescinded = 4,

    /// <summary>Ran past <see cref="Offer.ExpiresOn"/> without a response.</summary>
    Expired = 5,
}
