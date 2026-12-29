namespace Nullref.LocumTenens.DataStorage.Services.Core.Features.Notification.Models;

/// <summary>
/// One notification, transport-agnostic: the title and body a person reads, plus the data a client
/// needs to route the tap.
/// </summary>
/// <remarks>
/// <para>
/// The property is <see cref="Category"/> rather than anything named for a discipline:
/// <c>Discipline</c> is a real clinical taxonomy entity in this repo and a second meaning for the
/// word would be read wrong by everyone who met it second.
/// </para>
/// <para>
/// <see cref="Data"/> is deliberately string-to-string. FCM, APNs and Web Push all carry custom
/// payload as a flat string map, so anything richer would have to be serialized at the edge anyway,
/// and pretending otherwise here just moves the stringly-typed boundary somewhere less obvious.
/// </para>
/// </remarks>
public class NotificationMessage
{
    public NotificationCategoryConstants Category { get; init; }

    public string Title { get; init; } = string.Empty;

    public string Body { get; init; } = string.Empty;

    public Dictionary<string, string> Data { get; init; } = [];
}
