namespace Nullref.LocumTenens.Domain.Types;

/// <summary>
/// Where a <see cref="Job"/> sits in the facility's publishing workflow. Stored as its underlying
/// <c>int</c> in the <c>status</c> column, so the numeric values are contractual — append new
/// stages, never renumber existing ones.
/// </summary>
/// <remarks>
/// <para>
/// This sits <i>on top of</i> <see cref="Job.IsActive"/>/<see cref="Job.IsDeleted"/> rather than
/// replacing them. The two flags stay the soft-delete pair the whole service layer filters on;
/// the status is the editorial state a facility drives. A public read is
/// <c>IsActive &amp;&amp; !IsDeleted &amp;&amp; Status == Published</c>, while the owning
/// facility's own list sees every status except a deleted row.
/// </para>
/// <para>
/// Every posting seeded before this enum existed is <see cref="Published"/>, which is why
/// <see cref="Published"/> — not <see cref="Draft"/> — is what the seeder writes and what an
/// unset column would have to mean if one ever slipped through.
/// </para>
/// </remarks>
public enum JobStatusConstants
{
    /// <summary>Being written. Never visible to a clinician.</summary>
    Draft = 0,

    /// <summary>Live on the public board.</summary>
    Published = 1,

    /// <summary>Temporarily withdrawn from the board, and expected back.</summary>
    Paused = 2,

    /// <summary>Every open position has been filled — see <see cref="Job.FilledDate"/>.</summary>
    Filled = 3,

    /// <summary>Closed without filling. A terminal state.</summary>
    Closed = 4,
}
