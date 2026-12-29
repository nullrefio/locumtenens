namespace Nullref.LocumTenens.Domain.Types;

/// <summary>
/// The stage a <see cref="JobApplication"/> has reached in the facility's hiring pipeline. Stored
/// as its underlying <c>int</c> in the <c>status</c> column, so the numeric values are contractual
/// — append new stages, never renumber existing ones.
/// </summary>
/// <remarks>
/// <para>
/// Five stages, and only five. The the sister platform platform this schema is modeled on carries
/// eight (adding Shortlisted, Rejected and Withdrawn), which is more than a recruiter will
/// actually maintain: Shortlisted and Reviewed collapse into each other in practice, and a board
/// with eight columns is a board nobody keeps current. Every stage here is one a facility
/// genuinely moves an application into.
/// </para>
/// <para>
/// Rejection and withdrawal are deliberately <b>not</b> stages. They are not points on the way to
/// being hired — they are exits, and modeling them as stages is what forces a pipeline board to
/// carry two dead columns. They live on <see cref="JobApplication"/> as the orthogonal
/// <c>IsWithdrawn</c> (the clinician pulled out) and <c>IsArchived</c> (the facility passed) flags,
/// so an archived application keeps the stage it had reached — which is the useful thing to know
/// later — instead of losing it.
/// </para>
/// </remarks>
public enum JobApplicationStatusConstants
{
    /// <summary>Submitted by the clinician and not yet opened by the facility.</summary>
    New = 0,

    /// <summary>A facility user has read the application. Set automatically on first open.</summary>
    Reviewed = 1,

    /// <summary>Interviews are underway.</summary>
    Interviewing = 2,

    /// <summary>An offer is out with the clinician.</summary>
    Offer = 3,

    /// <summary>The clinician accepted — the end of the pipeline.</summary>
    Hired = 4,
}
