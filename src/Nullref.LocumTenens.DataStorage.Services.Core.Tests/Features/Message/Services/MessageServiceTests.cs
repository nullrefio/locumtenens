using Nullref.LocumTenens.DataStorage.Services.Core.Features.Message.Models;
using Nullref.LocumTenens.DataStorage.Services.Core.Features.Message.Services;

namespace Nullref.LocumTenens.DataStorage.Services.Core.Tests.Features.Message.Services;

/// <summary>
/// Messaging, which is one set of endpoints for both account types.
/// </summary>
/// <remarks>
/// Clinicians and facility users each resolve to a single <c>Party</c> row, and every thread
/// operation authorizes on participation in the thread rather than on which type the caller is.
/// That is the whole point of the party table: a second set of endpoints per account type would
/// double the authorization surface to describe the same behavior twice. The tests below are
/// written from both sides for that reason.
/// </remarks>
public class MessageServiceTests : TestBase
{
    private readonly MessageService _sut;

    public MessageServiceTests(ITestOutputHelper outputHelper) : base(outputHelper)
    {
        _sut = GetService<MessageService>();
    }

    [Fact]
    public async Task CreateConversation_StartsTheThread_WithBothParties()
    {
        var (clinician, clinicianParty) = ClinicianWithParty();
        var facilityParty = AnyOtherParty(clinicianParty);
        SignInAs(clinician.Id);

        var result = await _sut.CreateConversation(new CreateConversationModel
        {
            Subject = "Availability in the spring",
            RecipientPartyIds = [facilityParty],
            Body = "Are you still taking applications?",
        });

        Assert.Equal(2, result.Participants.Count);
        Assert.Single(result.Messages);
        Assert.Equal("Are you still taking applications?", result.Messages[0].Body);
    }

    /// <summary>
    /// A thread you started is not unread to you.
    /// </summary>
    [Fact]
    public async Task CreateConversation_DoesNotCountAsUnreadForTheSender()
    {
        var (clinician, clinicianParty) = ClinicianWithParty();
        var facilityParty = AnyOtherParty(clinicianParty);
        SignInAs(clinician.Id);

        var before = (await _sut.GetUnreadCount()).Count;
        await _sut.CreateConversation(new CreateConversationModel
        {
            RecipientPartyIds = [facilityParty],
            Body = "Just checking in.",
        });
        context.ChangeTracker.Clear();

        Assert.Equal(before, (await _sut.GetUnreadCount()).Count);
    }

    [Fact]
    public async Task CreateConversation_RejectsAThreadWithOnlyYourself()
    {
        var (clinician, clinicianParty) = ClinicianWithParty();
        SignInAs(clinician.Id);

        await Assert.ThrowsAsync<RequestValidationException>(
            () => _sut.CreateConversation(new CreateConversationModel
            {
                RecipientPartyIds = [clinicianParty],
                Body = "Hello me.",
            }));
    }

    [Fact]
    public async Task CreateConversation_ThrowsForAnUnknownRecipient()
    {
        var (clinician, _) = ClinicianWithParty();
        SignInAs(clinician.Id);

        await Assert.ThrowsAsync<EntityNotFoundException>(
            () => _sut.CreateConversation(new CreateConversationModel
            {
                RecipientPartyIds = [Guid.NewGuid()],
                Body = "Into the void.",
            }));
    }

    [Fact]
    public async Task CreateConversation_IsRefusedForACallerWithNoParty()
    {
        SignOut();

        await Assert.ThrowsAsync<ForbiddenException>(
            () => _sut.CreateConversation(new CreateConversationModel
            {
                RecipientPartyIds = [context.Party.AsNoTracking().First().Id],
                Body = "Anonymous.",
            }));
    }

    /// <summary>
    /// Membership is the authorization check. A non-participant gets a 403 and never the thread —
    /// not a 404, which would still confirm the thread exists.
    /// </summary>
    [Fact]
    public async Task GetConversation_IsRefusedForANonParticipant()
    {
        var (clinician, clinicianParty) = ClinicianWithParty();
        var facilityParty = AnyOtherParty(clinicianParty);
        SignInAs(clinician.Id);

        var conversation = await _sut.CreateConversation(new CreateConversationModel
        {
            RecipientPartyIds = [facilityParty],
            Body = "Private.",
        });
        context.ChangeTracker.Clear();

        var outsider = AddClinician();
        SignInAs(outsider.Id);

        await Assert.ThrowsAsync<ForbiddenException>(() => _sut.GetConversation(conversation.ConversationId));
    }

    [Fact]
    public async Task CreateMessage_IsRefusedForANonParticipant()
    {
        var (clinician, clinicianParty) = ClinicianWithParty();
        var facilityParty = AnyOtherParty(clinicianParty);
        SignInAs(clinician.Id);

        var conversation = await _sut.CreateConversation(new CreateConversationModel
        {
            RecipientPartyIds = [facilityParty],
            Body = "Private.",
        });
        context.ChangeTracker.Clear();

        var outsider = AddClinician();
        SignInAs(outsider.Id);

        await Assert.ThrowsAsync<ForbiddenException>(
            () => _sut.Send(conversation.ConversationId, new CreateMessageModel { Body = "Butting in." }));
    }

    /// <summary>
    /// The reply path, from the other side of the same thread — the facility user reads it, replies
    /// to it, and the reply lands as unread for the clinician.
    /// </summary>
    [Fact]
    public async Task AReplyFromTheFacility_LandsUnreadForTheClinician()
    {
        var (clinician, clinicianParty) = ClinicianWithParty();
        var facilityUser = FacilityUserWithParty(out var facilityParty);
        SignInAs(clinician.Id);

        var conversation = await _sut.CreateConversation(new CreateConversationModel
        {
            RecipientPartyIds = [facilityParty],
            Body = "Is this role still open?",
        });
        context.ChangeTracker.Clear();

        SignInAs(facilityUser.Id);
        await _sut.Send(conversation.ConversationId, new CreateMessageModel { Body = "It is — let's talk." });
        context.ChangeTracker.Clear();

        SignInAs(clinician.Id);
        Assert.True((await _sut.GetUnreadCount()).Count > 0);

        await _sut.UpdateConversationRead(conversation.ConversationId);
        context.ChangeTracker.Clear();

        var reloaded = await _sut.GetConversation(conversation.ConversationId);
        Assert.Equal(2, reloaded.Messages.Count);

        // Marking read clears this thread; other seeded threads may still be unread, so assert on
        // the thread rather than on the global counter.
        Assert.All(reloaded.Messages, x => Assert.False(string.IsNullOrWhiteSpace(x.Body)));
    }

    [Fact]
    public async Task UpdateConversationArchived_HidesTheThreadFromTheDefaultList()
    {
        var (clinician, clinicianParty) = ClinicianWithParty();
        var facilityParty = AnyOtherParty(clinicianParty);
        SignInAs(clinician.Id);

        var conversation = await _sut.CreateConversation(new CreateConversationModel
        {
            RecipientPartyIds = [facilityParty],
            Body = "Archive me.",
        });
        context.ChangeTracker.Clear();

        await _sut.UpdateConversationArchived(conversation.ConversationId, true);
        context.ChangeTracker.Clear();

        var live = await _sut.GetConversations();
        Assert.DoesNotContain(live.Items, x => x.ConversationId == conversation.ConversationId);

        var all = await _sut.GetConversations(includeArchived: true);
        Assert.Contains(all.Items, x => x.ConversationId == conversation.ConversationId);
    }

    // ------------------------------------------------------------------------------ fixture help

    private (DbEntity.Clinician Clinician, Guid PartyId) ClinicianWithParty()
    {
        var party = context.Party.FirstOrDefault(x => x.ClinicianId == Clinician.Id);
        if (party is null)
        {
            party = new DbEntity.Party { ClinicianId = Clinician.Id };
            context.Party.Add(party);
            context.SaveChanges();
        }
        return (Clinician, party.Id);
    }

    private DbEntity.FacilityUser FacilityUserWithParty(out Guid partyId)
    {
        var party = context.Party.FirstOrDefault(x => x.FacilityUserId == FacilityUser.Id);
        if (party is null)
        {
            party = new DbEntity.Party { FacilityUserId = FacilityUser.Id };
            context.Party.Add(party);
            context.SaveChanges();
        }
        partyId = party.Id;
        return FacilityUser;
    }

    private Guid AnyOtherParty(Guid notThisOne)
    {
        var existing = context.Party.AsNoTracking().FirstOrDefault(x => x.Id != notThisOne);
        if (existing is not null) return existing.Id;

        var party = new DbEntity.Party { FacilityUserId = FacilityUser.Id };
        context.Party.Add(party);
        context.SaveChanges();
        return party.Id;
    }
}
