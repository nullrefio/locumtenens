namespace Nullref.LocumTenens.Domain.Types;

/// <summary>
/// How far a <see cref="ClinicianReference"/> has got. Stored as its underlying <c>int</c>, so the
/// numeric values are contractual — append, never renumber.
/// </summary>
/// <remarks>
/// A row the resume parser produced is <see cref="Pending"/>: Docuparse returns a referee once it
/// has found a contact detail, which says the CV named them, not that anyone has spoken to them.
/// </remarks>
public enum ReferenceStatusConstants
{
    /// <summary>Named by the clinician, or found on a CV; nobody has been contacted.</summary>
    Pending = 0,

    /// <summary>A request has gone out — see <see cref="ClinicianReference.RequestedTimestamp"/>.</summary>
    Contacted = 1,

    /// <summary>The referee replied — see <see cref="ClinicianReference.RespondedTimestamp"/>.</summary>
    Responded = 2,

    /// <summary>The referee declined to give a reference.</summary>
    Declined = 3,
}
