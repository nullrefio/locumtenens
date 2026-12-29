using System.ComponentModel;
using System.ComponentModel.DataAnnotations;

namespace Nullref.LocumTenens.DataStorage.Services.Core.Features.Message.Models;

/// <summary>
/// The caller's unread-message badge. A model rather than a bare <c>int</c> because every API
/// response is an <c>IModel</c> (standards.md §15), and because the CQRS generator only
/// null-guards reference-type results.
/// </summary>
[ReadOnly(true)]
public class UnreadCountModel : AbstractValidatableModel, IModel
{
    [Required]
    public int Count { get; internal set; }
}
