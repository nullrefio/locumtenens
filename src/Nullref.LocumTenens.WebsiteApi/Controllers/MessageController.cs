using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Nullref.LocumTenens.DataStorage.Services.Core.Features.Message.Commands;
using Nullref.LocumTenens.DataStorage.Services.Core.Features.Message.Models;
using Nullref.LocumTenens.DataStorage.Services.Core.Features.Message.Queries;
using Nullref.LocumTenens.DataStorage.Services.Core.Features.Message.Services;
using Swashbuckle.AspNetCore.Annotations;

namespace Nullref.LocumTenens.WebsiteApi.Controllers;

/// <summary>
/// Messaging, for both account types through one controller.
/// </summary>
/// <remarks>
/// There is deliberately no clinician-side and facility-side variant of these routes: the bearer
/// token carries only a user id, which the service resolves to the party row that both account
/// types have. Do not add a per-type copy of this controller.
/// </remarks>
[Route($"api/v{{version:apiVersion}}/{ControllerMainPath}")]
[Authorize]
public class MessageController(IMediator mediator)
    : AppControllerBase(mediator)
{
    internal const string ControllerMainPath = "message";
    internal const string ConversationsPath = "conversation";
    internal const string ConversationPath = "conversation/{conversationId:guid}";
    internal const string ReadPath = "conversation/{conversationId:guid}/read";
    internal const string ArchivePath = "conversation/{conversationId:guid}/archive";
    internal const string UnreadCountPath = "unread-count";

    [SwaggerOperation(Summary = "Gets the caller's conversations, newest activity first")]
    [HttpGet(ConversationsPath)]
    public async Task<ActionResult<ListItemsModel<ConversationListModel>>> GetConversations([FromQuery] bool includeArchived = false)
        => Ok(await _mediator.Send(new GetConversationsMessageQuery(includeArchived)));

    [SwaggerOperation(Summary = "Gets one conversation and its messages")]
    [HttpGet(ConversationPath)]
    public async Task<ActionResult<ConversationModel>> GetConversation([FromRoute][Required] Guid conversationId)
        => Ok(await _mediator.Send(new GetConversationMessageQuery(conversationId)));

    [SwaggerOperation(Summary = "Starts a conversation with an opening message")]
    [HttpPost(ConversationsPath)]
    public async Task<ActionResult<ConversationModel>> CreateConversation([FromBody][Required] CreateConversationModel model)
        => Ok(await _mediator.Send(new CreateConversationMessageCommand(model)));

    [SwaggerOperation(Summary = "Sends a message on an existing conversation")]
    [HttpPost(ConversationPath)]
    public async Task<ActionResult<MessageModel>> CreateMessage(
        [FromRoute][Required] Guid conversationId,
        [FromBody][Required] CreateMessageModel model)
        => Ok(await _mediator.Send(new SendMessageCommand(conversationId, model)));

    [SwaggerOperation(Summary = "Marks a conversation read up to now for the caller")]
    [HttpPut(ReadPath)]
    public async Task<ActionResult<ConversationModel>> UpdateRead([FromRoute][Required] Guid conversationId)
        => Ok(await _mediator.Send(new UpdateConversationReadMessageCommand(conversationId)));

    [SwaggerOperation(Summary = "Archives or restores a conversation for the caller only")]
    [HttpPut(ArchivePath)]
    public async Task<ActionResult> UpdateArchived([FromRoute][Required] Guid conversationId, [FromQuery] bool isArchived = true)
    {
        await _mediator.Send(new UpdateConversationArchivedMessageCommand(conversationId, isArchived));
        return NoContent();
    }

    [SwaggerOperation(Summary = "Gets the caller's unread message count, for the header badge")]
    [HttpGet(UnreadCountPath)]
    public async Task<ActionResult<UnreadCountModel>> GetUnreadCount()
        => Ok(await _mediator.Send(new GetUnreadCountMessageQuery()));
}
