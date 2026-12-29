using Nullref.LocumTenens.DataStorage.Services.Core.Features.Message.Models;

namespace Nullref.LocumTenens.DataStorage.Services.Core.Features.Message.Utilities;

public static class Extensions
{
    public const string ClinicianKind = "clinician";
    public const string FacilityKind = "facility";

    /// <summary>
    /// A party whose account has been deleted. Both foreign keys on <c>Party</c> are
    /// <c>SetNull</c>, so this is a real and expected state rather than corruption — the thread
    /// outlives the account, and the other participants still need to be able to read it.
    /// </summary>
    public const string FormerKind = "former";

    /// <summary>
    /// The navigations the mappers below read: a party's identity lives on whichever of its two
    /// nullable account references is set, and a facility user's name needs their facility.
    /// </summary>
    public static IQueryable<DbEntity.Conversation> WithThreadIncludes(this IQueryable<DbEntity.Conversation> source)
        => source
            .Include(x => x.Job)
            .Include(x => x.ParticipantList).ThenInclude(p => p.Party).ThenInclude(p => p!.Clinician)
            .Include(x => x.ParticipantList).ThenInclude(p => p.Party).ThenInclude(p => p!.FacilityUser).ThenInclude(u => u!.Facility);

    public static string DisplayName(this DbEntity.Party? party)
    {
        if (party?.Clinician is { } clinician)
            return $"{clinician.FirstName} {clinician.LastName}";
        if (party?.FacilityUser is { } facilityUser)
            return $"{facilityUser.FirstName} {facilityUser.LastName}";
        return "Former member";
    }

    public static string Kind(this DbEntity.Party? party)
    {
        if (party?.ClinicianId is not null) return ClinicianKind;
        if (party?.FacilityUserId is not null) return FacilityKind;
        return FormerKind;
    }

    public static ConversationParticipantModel ToModel(this DbEntity.ConversationParticipant item, Guid callerPartyId)
        => new()
        {
            PartyId = item.PartyId,
            Name = item.Party.DisplayName(),
            Kind = item.Party.Kind(),
            Organization = item.Party?.FacilityUser?.Facility?.Name,
            ClinicianSlug = item.Party?.Clinician?.Slug,
            IsSelf = item.PartyId == callerPartyId,
        };

    public static MessageModel ToModel(this DbEntity.Message item, Guid callerPartyId, string senderName)
        => new()
        {
            MessageId = item.Id,
            ConversationId = item.ConversationId,
            SenderPartyId = item.SenderPartyId,
            SenderName = senderName,
            IsFromSelf = item.SenderPartyId == callerPartyId,
            Body = item.Body,
            SentTimestamp = item.SentTimestamp.ToLocalDateTime(),
            CanDelete = item.SenderPartyId == callerPartyId,
        };

    public static ConversationListModel ToListModel(
        this DbEntity.Conversation item,
        DbEntity.ConversationParticipant callerParticipant,
        int unreadCount)
        => new()
        {
            ConversationId = item.Id,
            Subject = item.Subject,
            JobId = item.JobId,
            JobReferenceId = item.Job?.ReferenceId,
            LastMessagePreview = item.LastMessagePreview,
            LastMessageTimestamp = item.LastMessageTimestamp.ToLocalDateTime(),
            UnreadCount = unreadCount,
            IsArchived = callerParticipant.IsArchived,
            Participants = item.ParticipantList
                .Select(x => x.ToModel(callerParticipant.PartyId))
                .ToList(),
        };

    /// <summary>
    /// The first 200 characters of a message, on one line. Newlines are collapsed because an inbox
    /// row is a single line and a preview that starts with a blank one looks like an empty thread.
    /// </summary>
    public static string ToPreview(this string body)
    {
        var flattened = body.Replace("\r", " ").Replace("\n", " ").Trim();
        while (flattened.Contains("  ")) flattened = flattened.Replace("  ", " ");
        return flattened.Length <= DbEntity.Conversation.MaxLengthValues.LastMessagePreview
            ? flattened
            : flattened[..DbEntity.Conversation.MaxLengthValues.LastMessagePreview];
    }
}
