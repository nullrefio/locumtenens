namespace Nullref.LocumTenens.Integrations.Hirehub.Services;

public interface IHirehubClinicianService
{
    /// <summary>
    /// Translates <paramref name="clinician"/> into HireHub's person (name, email, phone) and
    /// upserts it (as a batch of one: the Integration API has no single-item write). Call it after registration or a profile update has been saved. An inactive
    /// account is not sent. The resume is a separate call - see <see cref="UploadResume(Guid)"/>.
    /// </summary>
    Task<HirehubPushResult> Push(DbEntity.Clinician clinician);

    Task<HirehubPushResult> Push(Guid clinicianId);

    /// <summary>
    /// Uploads the clinician's CV - the typeset <c>CurriculumVitae</c> document if they have one,
    /// else their current <c>Resume</c> (a PDF, DOC or DOCX up to 10 MB; HireHub keeps the
    /// latest). Skipped when there is no such document. Sent as a batch of one.
    /// </summary>
    Task<HirehubPushResult> UploadResume(Guid clinicianId);

    /// <summary>
    /// Pushes every active clinician, or only those created or changed at or after
    /// <paramref name="since"/> (UTC), up to <see cref="HirehubSettings.SyncBatchSize"/> (never more than
    /// HireHub's 250) per <c>:batch</c> request, and uploads the resume of any clinician HireHub does
    /// not hold one for yet, <see cref="CandidateClientExtensions.MaxResumeBatchSize"/> per request.
    /// </summary>
    Task<HirehubSyncResult> Sync(DateTime? since = null, IHirehubSyncProgress? progress = null);
}

[ScopedLifetime]
public sealed class HirehubClinicianService : HirehubServiceBase, IHirehubClinicianService
{
    public HirehubClinicianService(
        ILoggerFactory loggerFactory,
        DataContext context,
        HirehubSettings settings,
        IHireHubIntegrationClient client)
        : base(loggerFactory, context, settings, client)
    {
    }

    public Task<HirehubPushResult> Push(DbEntity.Clinician clinician)
    {
        clinician.ThrowIfArgumentNull();
        return Execute(clinician.Id, HirehubExternalId.For(clinician.Id), async () => (await PushBatch([clinician]))[0]);
    }

    public Task<HirehubPushResult> Push(Guid clinicianId)
        => Execute(clinicianId, HirehubExternalId.For(clinicianId), async () =>
        {
            var clinician = await _context.Clinician.AsNoTracking().FirstOrDefaultAsync(x => x.Id == clinicianId);
            return clinician is null
                ? HirehubPushResult.Failed(clinicianId, HirehubExternalId.For(clinicianId), $"Clinician {clinicianId} was not found.", "entity_not_found")
                : (await PushBatch([clinician]))[0];
        });

    public Task<HirehubPushResult> UploadResume(Guid clinicianId)
        => Execute(clinicianId, HirehubExternalId.For(clinicianId), async () => (await UploadResumes([clinicianId]))[0]);

    public async Task<HirehubSyncResult> Sync(DateTime? since = null, IHirehubSyncProgress? progress = null)
    {
        if (!_settings.IsConfigured) return NotConfigured();

        var query = _context.Clinician.AsNoTracking().Where(x => x.IsActive);
        if (since is { } from)
        {
            query = query.Where(x => x.ModifiedTimestamp >= from || x.CreatedTimestamp >= from);
        }

        var ids = await query.OrderBy(x => x.CreatedTimestamp).Select(x => x.Id).ToListAsync();
        var resumesUploaded = 0;
        var result = await SyncAllBatched(
            HirehubSyncStage.Candidates,
            ids,
            chunk => _context.Clinician.AsNoTracking().Where(x => chunk.Contains(x.Id)).OrderBy(x => x.CreatedTimestamp).ToListAsync(),
            async clinicians =>
            {
                var pushed = await PushBatch(clinicians);

                // HireHub keeps the latest resume, so only a clinician it holds none for gets one.
                var withoutResume = clinicians
                    .Where((_, i) => pushed[i].Succeeded && pushed[i].Outcome != HirehubPushOutcome.Skipped && pushed[i].HasResume == false)
                    .Select(x => x.Id)
                    .ToList();
                if (withoutResume.Count > 0)
                {
                    resumesUploaded += (await UploadResumes(withoutResume))
                        .Count(x => x.Outcome is HirehubPushOutcome.Created or HirehubPushOutcome.Updated);
                }

                return pushed;
            },
            CandidateClientExtensions.MaxBatchSize,
            progress);
        result.ResumesUploaded = resumesUploaded;
        return result;
    }

    /// <summary>
    /// One <c>POST /candidates:batch</c> for <paramref name="clinicians"/>. An inactive clinician is
    /// skipped without being sent.
    /// </summary>
    private async Task<IReadOnlyList<HirehubPushResult>> PushBatch(IReadOnlyList<DbEntity.Clinician> clinicians)
    {
        var results = new HirehubPushResult[clinicians.Count];
        var pending = new List<(int Index, DbEntity.Clinician Clinician, BatchIntegrationCandidateItemModel Item)>();
        for (var i = 0; i < clinicians.Count; i++)
        {
            var clinician = clinicians[i];
            if (!clinician.IsActive)
            {
                results[i] = HirehubPushResult.Skipped(clinician.Id, HirehubExternalId.For(clinician.Id), "An inactive clinician is not sent to HireHub.");
                continue;
            }

            pending.Add((i, clinician, clinician.ToHirehubModel()));
        }

        if (pending.Count == 0) return results;

        var sent = await ExecuteBatch(
            pending,
            x => (x.Clinician.Id, x.Item.ExternalId),
            async batch =>
            {
                var response = await _client.Candidates.UpsertBatchAsync(
                    null, new BatchUpsertIntegrationCandidatesModel { Items = new Collection<BatchIntegrationCandidateItemModel>(batch.Select(x => x.Item).ToList()) });
                var answers = ByExternalId(response.Items, x => x.ExternalId);
                return (IReadOnlyList<HirehubPushResult>)batch.Select(x =>
                {
                    var entityId = x.Clinician.Id;
                    var externalId = x.Item.ExternalId;
                    return answers.TryGetValue(externalId, out var answer)
                        ? ToResult(entityId, externalId, answer.Status, answer.Error,
                            (created, applied) => HirehubPushResult.Sent(entityId, externalId, answer.Candidate?.CandidateId, created, applied, answer.Candidate?.HasResume))
                        : MissingAnswer(entityId, externalId, "clinician");
                }).ToList();
            });

        for (var i = 0; i < pending.Count; i++)
        {
            results[pending[i].Index] = sent[i];
        }

        return results;
    }

    /// <summary>
    /// Uploads the CV of each clinician in <paramref name="clinicianIds"/> that has one HireHub takes,
    /// through <c>CandidateClientExtensions.UploadResumesManyAsync</c>: one request per
    /// <see cref="CandidateClientExtensions.MaxResumeBatchSize"/> files. One result per id, in order;
    /// a clinician with nothing to upload is skipped.
    /// </summary>
    private async Task<IReadOnlyList<HirehubPushResult>> UploadResumes(IReadOnlyList<Guid> clinicianIds)
    {
        var results = new HirehubPushResult[clinicianIds.Count];
        for (var start = 0; start < clinicianIds.Count; start += CandidateClientExtensions.MaxResumeBatchSize)
        {
            var ids = clinicianIds.Skip(start).Take(CandidateClientExtensions.MaxResumeBatchSize).ToList();
            var documents = await _context.ClinicianDocument.AsNoTracking()
                .Where(x => ids.Contains(x.ClinicianId)
                            && (x.DocumentType == DocumentTypeConstants.Resume || x.DocumentType == DocumentTypeConstants.CurriculumVitae))
                // The typeset CV is the one the clinician wants facilities to see; the parsed resume is the fallback.
                .OrderByDescending(x => x.DocumentType == DocumentTypeConstants.CurriculumVitae)
                .ThenByDescending(x => x.IsCurrent)
                .ThenByDescending(x => x.CreatedTimestamp)
                .ToListAsync();

            var pending = new List<(int Index, Guid ClinicianId, DbEntity.ClinicianDocument Document)>();
            for (var i = 0; i < ids.Count; i++)
            {
                var resume = documents.Where(x => x.ClinicianId == ids[i]).FirstOrDefault(x => x.IsHirehubResume());
                if (resume is null)
                {
                    results[start + i] = HirehubPushResult.Skipped(ids[i], HirehubExternalId.For(ids[i]), "The clinician has no PDF, DOC or DOCX resume or CV of 10 MB or less.");
                    continue;
                }

                pending.Add((start + i, ids[i], resume));
            }

            if (pending.Count == 0) continue;

            var sent = await ExecuteBatch(
                pending,
                x => (x.ClinicianId, HirehubExternalId.For(x.ClinicianId)),
                async batch =>
                {
                    var files = batch.Select(x => new CandidateResumeFile(HirehubExternalId.For(x.ClinicianId), x.Document.Content, x.Document.FileName, x.Document.ContentType));
                    var response = await _client.Candidates.UploadResumesManyAsync(files, batchSize: CandidateClientExtensions.MaxResumeBatchSize);
                    var answers = ByExternalId(response.Items, x => x.ExternalId);
                    return (IReadOnlyList<HirehubPushResult>)batch.Select(x =>
                    {
                        var externalId = HirehubExternalId.For(x.ClinicianId);
                        return answers.TryGetValue(externalId, out var answer)
                            ? ToResult(x.ClinicianId, externalId, answer.Status, answer.Error,
                                (created, applied) => HirehubPushResult.Sent(x.ClinicianId, externalId, answer.Candidate?.CandidateId, created, applied, answer.Candidate?.HasResume))
                            : MissingAnswer(x.ClinicianId, externalId, "resume");
                    }).ToList();
                });

            for (var i = 0; i < pending.Count; i++)
            {
                results[pending[i].Index] = sent[i];
            }
        }

        return results;
    }
}
