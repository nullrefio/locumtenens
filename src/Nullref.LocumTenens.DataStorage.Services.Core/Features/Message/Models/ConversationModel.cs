using System.ComponentModel;
using System.ComponentModel.DataAnnotations;

namespace Nullref.LocumTenens.DataStorage.Services.Core.Features.Message.Models;

/// <summary>A thread with its messages. A superset of <see cref="ConversationListModel"/>.</summary>
[ReadOnly(true)]
public class ConversationModel : ConversationListModel
{
    [Required]
    public List<MessageModel> Messages { get; internal set; } = [];
}
