namespace Nullref.LocumTenens.DataStorage.Entity;

/// <summary>
/// The messaging identity shared by the two login-able account types. A <see cref="Clinician"/>
/// and a <see cref="FacilityUser"/> each own exactly one <see cref="Party"/> row, which is what
/// <see cref="Conversation"/>, <see cref="ConversationParticipant"/> and <see cref="Message"/>
/// point at — so a message's sender is a single real foreign key rather than a
/// discriminator-plus-loose-guid pair.
/// </summary>
/// <remarks>
/// A <see cref="Facility"/> is deliberately not a party: it has no credentials and cannot log in,
/// so it cannot send a message. A clinician "messaging a facility" is messaging one of its users.
/// Both foreign keys are nullable and delete with <c>SetNull</c>, so deleting an account preserves
/// the conversation history it took part in as an anonymous party rather than blocking the delete
/// — a messaging identity outlives its credentials.
/// </remarks>
public class Party : AuditableEntityBase
{
    [PrimaryKeyExtended(clustered: false)]
    public Guid Id { get; internal set; } = Guid.NewGuid();

    [Indexed(isUnique: true)]
    public Guid? ClinicianId { get; set; }

    [Indexed(isUnique: true)]
    public Guid? FacilityUserId { get; set; }

    // Navigation properties
    public virtual Clinician? Clinician { get; set; }
    public virtual FacilityUser? FacilityUser { get; set; }
    public virtual List<ConversationParticipant> ConversationParticipantList { get; set; } = [];
    public virtual List<Message> SentMessageList { get; set; } = [];
}
