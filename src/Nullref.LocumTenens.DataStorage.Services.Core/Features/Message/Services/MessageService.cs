using Nullref.Common.ModelBases.Exceptions;
using Nullref.LocumTenens.DataStorage.Services.Core.Features.Message.Models;
using Nullref.LocumTenens.DataStorage.Services.Core.Features.Message.Utilities;

namespace Nullref.LocumTenens.DataStorage.Services.Core.Features.Message.Services;

public interface IMessageService
{
    [QueryMethod]
    Task<ListItemsModel<ConversationListModel>> GetConversations(bool includeArchived = false);
    [QueryMethod]
    Task<ConversationModel> GetConversation(Guid conversationId);
    [CommandMethod]
    Task<ConversationModel> CreateConversation(CreateConversationModel model);
    [CommandMethod]
    Task<MessageModel> Send(Guid conversationId, CreateMessageModel model);
    [CommandMethod]
    Task<ConversationModel> UpdateConversationRead(Guid conversationId);
    [CommandMethod]
    Task UpdateConversationArchived(Guid conversationId, bool isArchived);
    [QueryMethod]
    Task<UnreadCountModel> GetUnreadCount();
}

/// <summary>
/// Messaging, for both account types through one service.
/// </summary>
/// <remarks>
/// There is deliberately no clinician-side and facility-side variant of these endpoints. The
/// bearer token carries only a user id; this service resolves it to the <c>Party</c> row that a
/// clinician and a facility user both have, and from there the two are indistinguishable — which
/// is the entire point of the party table. Adding a second set of endpoints per account type would
/// double the authorization surface to describe the same behavior twice.
/// </remarks>
[ScopedLifetime]
public class MessageService : ServiceBase, IMessageService
{
    public MessageService(IServiceConfiguration serviceConfiguration)
        : base(serviceConfiguration)
    {
    }

    public async Task<ListItemsModel<ConversationListModel>> GetConversations(bool includeArchived = false)
    {
        var partyId = await GetCallerPartyId();

        var participantRows = await _context.ConversationParticipant
            .AsNoTracking()
            .Where(x => x.PartyId == partyId && (includeArchived || !x.IsArchived))
            .ToListAsync();

        var conversationIds = participantRows.Select(x => x.ConversationId).ToList();

        var conversations = await _context.Conversation
            .AsNoTracking()
            .WithThreadIncludes()
            .Where(x => conversationIds.Contains(x.Id))
            .OrderByDescending(x => x.LastMessageTimestamp)
            .ToListAsync();

        // One query for every thread's unread count rather than one per thread. A message counts
        // as unread when it is newer than this party's LastReadTimestamp and this party did not
        // send it — a thread you just replied to is not unread because of your own reply.
        var readMarks = participantRows.ToDictionary(x => x.ConversationId, x => x.LastReadTimestamp);
        var unreadRows = await _context.Message
            .AsNoTracking()
            .Where(x => conversationIds.Contains(x.ConversationId) && !x.IsDeleted && x.SenderPartyId != partyId)
            .Select(x => new { x.ConversationId, x.SentTimestamp })
            .ToListAsync();

        var unreadCounts = unreadRows
            .Where(x => readMarks.GetValueOrDefault(x.ConversationId) is not { } mark || x.SentTimestamp > mark)
            .GroupBy(x => x.ConversationId)
            .ToDictionary(x => x.Key, x => x.Count());

        var participantById = participantRows.ToDictionary(x => x.ConversationId);

        return conversations
            .Select(x => x.ToListModel(participantById[x.Id], unreadCounts.GetValueOrDefault(x.Id)))
            .ToListModel(new SearchCriteriaModel());
    }

    public async Task<ConversationModel> GetConversation(Guid conversationId)
    {
        var partyId = await GetCallerPartyId();
        var participant = await GetParticipantOrForbid(conversationId, partyId);

        var conversation = await _context.Conversation
            .AsNoTracking()
            .WithThreadIncludes()
            .FirstOrDefaultAsync(x => x.Id == conversationId)
            .ThrowIfNotFoundAsync(nameof(_context.Conversation));

        var messages = await _context.Message
            .AsNoTracking()
            .Where(x => x.ConversationId == conversationId && !x.IsDeleted)
            .OrderBy(x => x.SentTimestamp)
            .ToListAsync();

        var namesByParty = conversation.ParticipantList
            .ToDictionary(x => x.PartyId, x => x.Party.DisplayName());

        var unread = messages.Count(x =>
            x.SenderPartyId != partyId
            && (participant.LastReadTimestamp is not { } mark || x.SentTimestamp > mark));

        var model = conversation.ToListModel(participant, unread);

        return new ConversationModel
        {
            ConversationId = model.ConversationId,
            Subject = model.Subject,
            JobId = model.JobId,
            JobReferenceId = model.JobReferenceId,
            LastMessagePreview = model.LastMessagePreview,
            LastMessageTimestamp = model.LastMessageTimestamp,
            UnreadCount = model.UnreadCount,
            IsArchived = model.IsArchived,
            Participants = model.Participants,
            Messages = messages
                .Select(x => x.ToModel(partyId, namesByParty.GetValueOrDefault(x.SenderPartyId, "Former member")))
                .ToList(),
        };
    }

    public async Task<ConversationModel> CreateConversation(CreateConversationModel model)
    {
        model.Validate();

        var partyId = await GetCallerPartyId();

        var recipientIds = model.RecipientPartyIds.Where(x => x != partyId).Distinct().ToList();
        if (recipientIds.Count == 0)
            throw new RequestValidationException(new Dictionary<string, IEnumerable<FieldErrorModel>>
            {
                [nameof(CreateConversationModel.RecipientPartyIds)] =
                    [new FieldErrorModel { Message = "A conversation needs at least one other participant." }],
            });

        var known = await _context.Party
            .AsNoTracking()
            .Where(x => recipientIds.Contains(x.Id))
            .Select(x => x.Id)
            .ToListAsync();

        if (known.Count != recipientIds.Count)
            throw new EntityNotFoundException(nameof(_context.Party));

        var now = _dateService.CurrentDate;
        var conversation = new DbEntity.Conversation
        {
            Subject = model.Subject,
            JobId = model.JobId,
            LastMessageTimestamp = now,
            LastMessagePreview = model.Body.ToPreview(),
        };
        _context.Conversation.Add(conversation);

        // The caller is added automatically and is marked read up to now — a thread you just
        // started is not unread to you.
        _context.ConversationParticipant.Add(new DbEntity.ConversationParticipant
        {
            ConversationId = conversation.Id,
            PartyId = partyId,
            LastReadTimestamp = now,
        });

        foreach (var recipientId in recipientIds)
        {
            _context.ConversationParticipant.Add(new DbEntity.ConversationParticipant
            {
                ConversationId = conversation.Id,
                PartyId = recipientId,
            });
        }

        _context.Message.Add(new DbEntity.Message
        {
            ConversationId = conversation.Id,
            SenderPartyId = partyId,
            Body = model.Body,
            SentTimestamp = now,
        });

        await _context.SaveChangesAsync();

        return await GetConversation(conversation.Id);
    }

    public async Task<MessageModel> Send(Guid conversationId, CreateMessageModel model)
    {
        model.Validate();

        var partyId = await GetCallerPartyId();
        var participant = await GetParticipantOrForbid(conversationId, partyId);

        var conversation = await _context.Conversation
            .FirstOrDefaultAsync(x => x.Id == conversationId)
            .ThrowIfNotFoundAsync(nameof(_context.Conversation));

        var now = _dateService.CurrentDate;
        var message = new DbEntity.Message
        {
            ConversationId = conversationId,
            SenderPartyId = partyId,
            Body = model.Body,
            SentTimestamp = now,
        };
        _context.Message.Add(message);

        conversation.LastMessageTimestamp = now;
        conversation.LastMessagePreview = model.Body.ToPreview();

        // Sending is reading: the sender's own message must not come back as unread to them, and
        // a reply is proof they have seen everything above it.
        participant.LastReadTimestamp = now;

        // Replying un-archives for the sender. A thread you are actively in is not filed away.
        participant.IsArchived = false;

        await _context.SaveChangesAsync();

        var senderName = await ResolvePartyName(partyId);
        return message.ToModel(partyId, senderName);
    }

    public async Task<ConversationModel> UpdateConversationRead(Guid conversationId)
    {
        var partyId = await GetCallerPartyId();
        var participant = await GetParticipantOrForbid(conversationId, partyId);

        participant.LastReadTimestamp = _dateService.CurrentDate;
        await _context.SaveChangesAsync();

        return await GetConversation(conversationId);
    }

    public async Task UpdateConversationArchived(Guid conversationId, bool isArchived)
    {
        var partyId = await GetCallerPartyId();
        var participant = await GetParticipantOrForbid(conversationId, partyId);

        // Archiving is per-participant, not per-thread: filing a conversation away is a statement
        // about your own inbox, not about anyone else's.
        participant.IsArchived = isArchived;
        await _context.SaveChangesAsync();
    }

    public async Task<UnreadCountModel> GetUnreadCount()
        => new() { Count = await CountUnread() };

    private async Task<int> CountUnread()
    {
        var partyId = await GetCallerPartyIdOrNull();
        if (partyId is null) return 0;

        var participantRows = await _context.ConversationParticipant
            .AsNoTracking()
            .Where(x => x.PartyId == partyId.Value && !x.IsArchived)
            .Select(x => new { x.ConversationId, x.LastReadTimestamp })
            .ToListAsync();

        if (participantRows.Count == 0) return 0;

        var readMarks = participantRows.ToDictionary(x => x.ConversationId, x => x.LastReadTimestamp);
        var conversationIds = readMarks.Keys.ToList();

        var rows = await _context.Message
            .AsNoTracking()
            .Where(x => conversationIds.Contains(x.ConversationId) && !x.IsDeleted && x.SenderPartyId != partyId.Value)
            .Select(x => new { x.ConversationId, x.SentTimestamp })
            .ToListAsync();

        return rows.Count(x => readMarks[x.ConversationId] is not { } mark || x.SentTimestamp > mark);
    }

    /// <summary>
    /// Membership is the authorization check for every thread operation. A non-participant gets a
    /// 403 rather than a 404, and never the thread.
    /// </summary>
    private async Task<DbEntity.ConversationParticipant> GetParticipantOrForbid(Guid conversationId, Guid partyId)
    {
        var participant = await _context.ConversationParticipant
            .FirstOrDefaultAsync(x => x.ConversationId == conversationId && x.PartyId == partyId);

        if (participant is null) throw new ForbiddenException();

        return participant;
    }

    private async Task<Guid> GetCallerPartyId()
        => await GetCallerPartyIdOrNull() ?? throw new ForbiddenException();

    /// <summary>
    /// Resolves the caller — whichever account type they are — to their single party row. This is
    /// the one place the two login-able types are unified, and the reason nothing downstream in
    /// this service ever asks which type it is dealing with.
    /// </summary>
    private async Task<Guid?> GetCallerPartyIdOrNull()
    {
        var userId = _userContextService.UserId;
        if (userId == Guid.Empty) return null;

        var party = await _context.Party
            .AsNoTracking()
            .FirstOrDefaultAsync(x => x.ClinicianId == userId || x.FacilityUserId == userId);

        return party?.Id;
    }

    private async Task<string> ResolvePartyName(Guid partyId)
    {
        var party = await _context.Party
            .AsNoTracking()
            .Include(x => x.Clinician)
            .Include(x => x.FacilityUser)
            .FirstOrDefaultAsync(x => x.Id == partyId);

        return party.DisplayName();
    }
}
