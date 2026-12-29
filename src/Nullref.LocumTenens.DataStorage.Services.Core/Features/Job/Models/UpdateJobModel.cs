namespace Nullref.LocumTenens.DataStorage.Services.Core.Features.Job.Models;

/// <summary>
/// A full replacement of an existing posting. Identical in shape to <see cref="CreateJobModel"/> —
/// the reference id, owning facility and posted date are never editable, so there is nothing to add
/// and nothing to take away.
/// </summary>
/// <remarks>
/// <see cref="CreateJobModel.PublishImmediately"/> is inherited but ignored on an update: moving a
/// posting between statuses is what the lifecycle endpoints are for, and folding it into the same
/// request that rewrites every field would mean a client could publish a job by accident while
/// fixing a typo. <see cref="CreateJobModel.Zip"/> is honored, and re-geocodes the posting.
/// </remarks>
public class UpdateJobModel : CreateJobModel, IModel
{
}
