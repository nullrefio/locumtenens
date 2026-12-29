using System.Security.Cryptography;
using Microsoft.Extensions.Logging;
using Nullref.Common.ModelBases.Exceptions;
using Nullref.Docuparse.Models;
using Nullref.Docuparse.Parsing;
using Nullref.LocumTenens.DataStorage.Services.Core.Features.ClinicianDocument.Models;
using Nullref.LocumTenens.DataStorage.Services.Core.Features.ClinicianDocument.Utilities;

namespace Nullref.LocumTenens.DataStorage.Services.Core.Features.ClinicianDocument.Services;

public interface IClinicianDocumentService
{
    [QueryMethod]
    Task<ListItemsModel<ClinicianDocumentModel>> GetDocuments();
    [QueryMethod]
    Task<ClinicianDocumentContentModel> GetDocumentContent(Guid clinicianDocumentId);
    [CommandMethod]
    Task<ParsedResumeModel> UploadDocument(UploadClinicianDocumentModel model);
    [QueryMethod]
    Task<ParsedResumeModel> GetParsedResume();
    [CommandMethod]
    Task<ParsedResumeModel> ReparseDocument(Guid clinicianDocumentId);
    [CommandMethod]
    Task DeleteDocument(Guid clinicianDocumentId);
}

/// <summary>
/// The clinician's uploaded documents, and the structured resume behind them.
/// </summary>
/// <remarks>
/// <para>
/// Every method is self-only: the clinician is <c>_userContextService.UserId</c> from the validated
/// bearer token, and no method takes a clinician id. A document id that belongs to somebody else
/// is a 404, not a 403 — a facility user probing ids should not be able to learn that a document
/// exists.
/// </para>
/// <para>
/// <b>The parse runs inline, inside the upload request.</b> Docuparse takes a second or two on a
/// normal CV and the clinician is standing on the page waiting for the result, so a background
/// worker would buy nothing but a spinner and a polling endpoint — and there is no worker host in
/// this solution to run it in (see <c>SavedSearchService</c>, which makes the same call about
/// alerts). If the parse ever grows an OCR path measured in tens of seconds, this is the method to
/// split.
/// </para>
/// <para>
/// A parse that throws does not fail the upload. The document is the thing the clinician asked to
/// store and a facility can read it either way; a parser that cannot make sense of one layout must
/// not cost someone their CV. The failure is logged, recorded on the row as a warning, and the
/// upload returns with empty sections and something honest to show for it.
/// </para>
/// </remarks>
[ScopedLifetime]
public class ClinicianDocumentService : ServiceBase, IClinicianDocumentService
{
    /// <summary>
    /// Fallback content type for a download. The stored one is whatever the browser claimed on
    /// upload, and browsers claim nothing at all often enough to matter.
    /// </summary>
    private const string DefaultContentType = "application/octet-stream";

    private readonly IResumeDocumentParser _parser;

    public ClinicianDocumentService(IServiceConfiguration serviceConfiguration, IResumeDocumentParser parser)
        : base(serviceConfiguration)
    {
        _parser = parser.ThrowIfArgumentNull();
    }

    public async Task<ListItemsModel<ClinicianDocumentModel>> GetDocuments()
    {
        var clinicianId = GetCallerClinicianId();

        var items = await _context.ClinicianDocument
            .AsNoTracking()
            .Where(x => x.ClinicianId == clinicianId)
            .OrderByDescending(x => x.IsCurrent)
            .ThenByDescending(x => x.CreatedTimestamp)
            .Select(x => new
            {
                // Projected rather than materialized: selecting the entity would pull every blob in
                // the list into memory to build a list of file names.
                x.Id, x.DocumentType, x.FileName, x.FileExtension, x.ContentType, x.ByteCount,
                x.IsCurrent, x.IsParsed, x.ParsedTimestamp, x.UsedOcr, x.ParsedItemCount,
                x.ParseWarnings, x.CreatedTimestamp,
            })
            .ToListAsync();

        return new ListItemsModel<ClinicianDocumentModel>
        {
            Items = items.Select(x => new ClinicianDocumentModel
            {
                ClinicianDocumentId = x.Id,
                DocumentType = x.DocumentType,
                FileName = x.FileName,
                FileExtension = x.FileExtension,
                ContentType = x.ContentType,
                ByteCount = x.ByteCount,
                IsCurrent = x.IsCurrent,
                IsParsed = x.IsParsed,
                ParsedTimestamp = x.ParsedTimestamp?.ToLocalDateTime(),
                UsedOcr = x.UsedOcr,
                ParsedItemCount = x.ParsedItemCount,
                ParseWarnings = (x.ParseWarnings ?? []).ToList(),
                UploadedTimestamp = x.CreatedTimestamp.ToLocalDateTime(),
            }).ToList(),
        };
    }

    public async Task<ClinicianDocumentContentModel> GetDocumentContent(Guid clinicianDocumentId)
    {
        var clinicianId = GetCallerClinicianId();

        var entity = await _context.ClinicianDocument
            .AsNoTracking()
            .FirstOrDefaultAsync(x => x.Id == clinicianDocumentId && x.ClinicianId == clinicianId)
            .ThrowIfNotFoundAsync(nameof(_context.ClinicianDocument));

        return new ClinicianDocumentContentModel
        {
            Content = entity.Content,
            FileName = entity.FileName,
            ContentType = string.IsNullOrWhiteSpace(entity.ContentType) ? DefaultContentType : entity.ContentType,
        };
    }

    public async Task<ParsedResumeModel> UploadDocument(UploadClinicianDocumentModel model)
    {
        model.Validate();

        var clinicianId = GetCallerClinicianId();

        var clinician = await _context.Clinician
            .FirstOrDefaultAsync(x => x.Id == clinicianId)
            .ThrowIfNotFoundAsync(nameof(_context.Clinician));

        var extension = NormalizeExtension(model.FileName);
        if (!_parser.CanParse(extension))
        {
            // Rejected here rather than stored-and-ignored: a document nothing can read is not a
            // resume, and telling someone at upload time is the only moment the message is useful.
            throw new RequestValidationException(new Dictionary<string, IEnumerable<FieldErrorModel>>
            {
                [nameof(UploadClinicianDocumentModel.FileName)] =
                [new FieldErrorModel
                {
                    Message = $"{extension} files cannot be read. Supported: {string.Join(", ", _parser.SupportedExtensions)}.",
                }],
            });
        }

        // Only one document of a type is current. Superseded resumes are kept — a facility that
        // already read one should still be able to open what it read.
        var previousCurrentDocumentIds = await _context.ClinicianDocument
            .Where(x => x.ClinicianId == clinicianId && x.DocumentType == model.DocumentType && x.IsCurrent)
            .Select(x => x.Id)
            .ToListAsync();

        await _context.ClinicianDocument
            .Where(x => x.ClinicianId == clinicianId && x.DocumentType == model.DocumentType && x.IsCurrent)
            .ForEachAsync(x => x.IsCurrent = false);

        var document = new DbEntity.ClinicianDocument
        {
            ClinicianId = clinicianId,
            DocumentType = model.DocumentType,
            FileName = model.FileName,
            FileExtension = extension,
            ContentType = model.ContentType,
            Content = model.Content,
            ByteCount = model.Content.LongLength,
            ContentHash = Convert.ToHexString(MD5.HashData(model.Content)).ToLowerInvariant(),
            IsCurrent = true,
        };

        _context.ClinicianDocument.Add(document);

        if (model.DocumentType == DocumentTypeConstants.Resume)
        {
            // Otherwise the previous resume's parsed rows (still AutoGenerated, still on the old
            // document id) would sit alongside the new parse's rows forever — the same table is read
            // by clinician id, not by document id, so a second upload would double every section.
            // Anything the clinician has since edited was already flipped to AutoGenerated = false
            // and survives this, same as a re-parse.
            foreach (var previousDocumentId in previousCurrentDocumentIds)
                await DeleteParsedRows(previousDocumentId);

            ImportResume(document, clinician);
        }

        await _context.SaveChangesAsync();

        return await BuildParsedResume(clinicianId, document.Id);
    }

    public async Task<ParsedResumeModel> GetParsedResume()
    {
        var clinicianId = GetCallerClinicianId();

        var documentId = await _context.ClinicianDocument
            .AsNoTracking()
            .Where(x => x.ClinicianId == clinicianId
                && x.DocumentType == DocumentTypeConstants.Resume
                && x.IsCurrent)
            .Select(x => (Guid?)x.Id)
            .FirstOrDefaultAsync();

        return await BuildParsedResume(clinicianId, documentId);
    }

    public async Task<ParsedResumeModel> ReparseDocument(Guid clinicianDocumentId)
    {
        var clinicianId = GetCallerClinicianId();

        var document = await _context.ClinicianDocument
            .FirstOrDefaultAsync(x => x.Id == clinicianDocumentId && x.ClinicianId == clinicianId)
            .ThrowIfNotFoundAsync(nameof(_context.ClinicianDocument));

        var clinician = await _context.Clinician
            .FirstOrDefaultAsync(x => x.Id == clinicianId)
            .ThrowIfNotFoundAsync(nameof(_context.Clinician));

        await DeleteParsedRows(clinicianDocumentId);

        ImportResume(document, clinician);
        document.IsCurrent = true;

        await _context.ClinicianDocument
            .Where(x => x.ClinicianId == clinicianId
                && x.DocumentType == document.DocumentType
                && x.Id != document.Id
                && x.IsCurrent)
            .ForEachAsync(x => x.IsCurrent = false);

        await _context.SaveChangesAsync();

        return await BuildParsedResume(clinicianId, document.Id);
    }

    public async Task DeleteDocument(Guid clinicianDocumentId)
    {
        var clinicianId = GetCallerClinicianId();

        var document = await _context.ClinicianDocument
            .FirstOrDefaultAsync(x => x.Id == clinicianDocumentId && x.ClinicianId == clinicianId)
            .ThrowIfNotFoundAsync(nameof(_context.ClinicianDocument));

        // Explicit rather than left to the cascade, so the rows go on the in-memory provider the
        // tests use as well as on PostgreSQL.
        await DeleteParsedRows(clinicianDocumentId);

        _context.DeleteItem(document);
        await _context.SaveChangesAsync();

        // Deleting the current resume promotes the most recent survivor. A clinician with two
        // resumes on file and none marked current has an empty CV page and no way to fix it.
        if (document.IsCurrent)
        {
            var replacement = await _context.ClinicianDocument
                .Where(x => x.ClinicianId == clinicianId && x.DocumentType == document.DocumentType)
                .OrderByDescending(x => x.CreatedTimestamp)
                .FirstOrDefaultAsync();

            if (replacement is not null)
            {
                replacement.IsCurrent = true;
                await _context.SaveChangesAsync();
            }
        }
    }

    /* ------------------------------------------------------------------ internals */

    /// <summary>
    /// Runs the parser and writes the rows. Never throws for a parse failure — see the remarks on
    /// the class.
    /// </summary>
    private void ImportResume(DbEntity.ClinicianDocument document, DbEntity.Clinician clinician)
    {
        document.ParsedTimestamp = _dateService.CurrentDate;
        document.IsParsed = true;

        ResumeStandardItem resume;
        try
        {
            resume = _parser.Parse(document.Content, document.FileExtension, new ParseParameter
            {
                // OCR is the difference between reading a scanned CV and storing a picture of one.
                AllowPdfOcr = true,
                IncludeLanguages = true,
                IncludeMajor = true,
                IncludeStateLicenses = true,
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Resume parse failed for document {DocumentId}", document.Id);
            document.ParseWarnings = ["The document could not be read. It has been saved, but nothing was extracted from it."];
            document.ParsedItemCount = 0;
            return;
        }

        if (resume is null)
        {
            document.ParseWarnings = ["The document could not be read. It has been saved, but nothing was extracted from it."];
            return;
        }

        var result = ResumeImporter.Import(
            resume, clinician, document, _context, name => ResolveState(name));

        document.PlainText = resume.PlainText;
        document.ParsedItemCount = result.RowCount;
        document.UsedOcr = resume.Source?.UsedOcr ?? false;
        document.ParserVersion = Truncate(resume.Source?.ParserVersion, DbEntity.ClinicianDocument.MaxLengthValues.ParserVersion);
        document.ParseElapsedMilliseconds = resume.Source?.ElapsedMilliseconds;
        document.ParseWarnings = resume.Source?.Warnings?.ToList() ?? [];

        // A hash the parser derived from the same bytes should match the one computed on upload.
        // Trusting the parser's is what keeps ContentHash comparable to ResumeStandardItem.UniqueKey.
        if (!string.IsNullOrWhiteSpace(resume.UniqueKey))
            document.ContentHash = resume.UniqueKey[..Math.Min(resume.UniqueKey.Length, DbEntity.ClinicianDocument.MaxLengthValues.ContentHash)];
    }

    /// <summary>
    /// Deletes only what a parse produced <b>and that the clinician has not since edited</b>. Rows
    /// entered by hand have a null <c>ClinicianDocumentId</c> and are matched by none of these; rows
    /// a clinician edited after a parse keep their original <c>ClinicianDocumentId</c> but have
    /// <c>AutoGenerated</c> flipped to <c>false</c> by <c>ClinicianCredentialService</c>, so the
    /// <c>AutoGenerated</c> check below is what actually protects an edited row from a later
    /// re-parse or delete — matching on the document id alone is not enough.
    /// </summary>
    private async Task DeleteParsedRows(Guid clinicianDocumentId)
    {
        await Remove(_context.ClinicianEmployment.Where(x => x.ClinicianDocumentId == clinicianDocumentId && x.AutoGenerated));
        await Remove(_context.ClinicianEducation.Where(x => x.ClinicianDocumentId == clinicianDocumentId && x.AutoGenerated));
        await Remove(_context.ClinicianSkill.Where(x => x.ClinicianDocumentId == clinicianDocumentId && x.AutoGenerated));
        await Remove(_context.ClinicianLanguage.Where(x => x.ClinicianDocumentId == clinicianDocumentId && x.AutoGenerated));
        await Remove(_context.ClinicianReference.Where(x => x.ClinicianDocumentId == clinicianDocumentId && x.AutoGenerated));
        await Remove(_context.ClinicianStateLicense.Where(x => x.ClinicianDocumentId == clinicianDocumentId && x.AutoGenerated));
        await Remove(_context.ClinicianCertification.Where(x => x.ClinicianDocumentId == clinicianDocumentId && x.AutoGenerated));
        await Remove(_context.ClinicianResidency.Where(x => x.ClinicianDocumentId == clinicianDocumentId && x.AutoGenerated));
        await Remove(_context.ClinicianFellowship.Where(x => x.ClinicianDocumentId == clinicianDocumentId && x.AutoGenerated));
        await Remove(_context.ClinicianInternship.Where(x => x.ClinicianDocumentId == clinicianDocumentId && x.AutoGenerated));
        await Remove(_context.ClinicianPublication.Where(x => x.ClinicianDocumentId == clinicianDocumentId && x.AutoGenerated));
        await Remove(_context.ClinicianPresentation.Where(x => x.ClinicianDocumentId == clinicianDocumentId && x.AutoGenerated));
        await Remove(_context.ClinicianResearch.Where(x => x.ClinicianDocumentId == clinicianDocumentId && x.AutoGenerated));
        await Remove(_context.ClinicianAward.Where(x => x.ClinicianDocumentId == clinicianDocumentId && x.AutoGenerated));
        await Remove(_context.ClinicianAchievement.Where(x => x.ClinicianDocumentId == clinicianDocumentId && x.AutoGenerated));
        await Remove(_context.ClinicianMembership.Where(x => x.ClinicianDocumentId == clinicianDocumentId && x.AutoGenerated));
        await Remove(_context.ClinicianCommittee.Where(x => x.ClinicianDocumentId == clinicianDocumentId && x.AutoGenerated));
        await Remove(_context.ClinicianCommunityActivity.Where(x => x.ClinicianDocumentId == clinicianDocumentId && x.AutoGenerated));
        await Remove(_context.ClinicianVolunteer.Where(x => x.ClinicianDocumentId == clinicianDocumentId && x.AutoGenerated));

        async Task Remove<T>(IQueryable<T> query) where T : class
        {
            var rows = await query.ToListAsync();
            if (rows.Count > 0) _context.RemoveRange(rows);
        }
    }

    private async Task<ParsedResumeModel> BuildParsedResume(Guid clinicianId, Guid? documentId)
    {
        var model = new ParsedResumeModel();

        if (documentId is null) return model;

        var document = await _context.ClinicianDocument
            .AsNoTracking()
            .FirstOrDefaultAsync(x => x.Id == documentId && x.ClinicianId == clinicianId);

        if (document is null) return model;

        model.Document = document.ToModel();

        model.Employment = (await Load(_context.ClinicianEmployment)).Select(x => x.ToModel()).ToList();
        model.Education = (await Load(_context.ClinicianEducation)).Select(x => x.ToModel()).ToList();
        model.Skills = (await Load(_context.ClinicianSkill)).Select(x => x.ToModel()).ToList();
        model.Languages = (await Load(_context.ClinicianLanguage)).Select(x => x.ToModel()).ToList();
        model.References = (await Load(_context.ClinicianReference)).Select(x => x.ToModel()).ToList();

        // Include(State) so the license model can carry the abbreviation — see the mapper.
        model.StateLicenses = (await _context.ClinicianStateLicense
                .AsNoTracking()
                .Include(x => x.State)
                .Where(x => x.ClinicianId == clinicianId)
                .OrderBy(x => x.SortOrder)
                .ToListAsync())
            .Select(x => x.ToModel())
            .ToList();

        model.Certifications = (await Load(_context.ClinicianCertification)).ToModelList();
        model.Residencies = (await Load(_context.ClinicianResidency)).ToModelList();
        model.Fellowships = (await Load(_context.ClinicianFellowship)).ToModelList();
        model.Internships = (await Load(_context.ClinicianInternship)).ToModelList();
        model.Publications = (await Load(_context.ClinicianPublication)).ToModelList();
        model.Presentations = (await Load(_context.ClinicianPresentation)).ToModelList();
        model.Research = (await Load(_context.ClinicianResearch)).ToModelList();
        model.Awards = (await Load(_context.ClinicianAward)).ToModelList();
        model.Achievements = (await Load(_context.ClinicianAchievement)).ToModelList();
        model.Memberships = (await Load(_context.ClinicianMembership)).ToModelList();
        model.Committees = (await Load(_context.ClinicianCommittee)).ToModelList();
        model.CommunityActivities = (await Load(_context.ClinicianCommunityActivity)).ToModelList();
        model.Volunteers = (await Load(_context.ClinicianVolunteer)).ToModelList();

        model.TotalItemCount =
            model.Employment.Count + model.Education.Count + model.Skills.Count + model.Languages.Count
            + model.References.Count + model.StateLicenses.Count + model.Certifications.Count
            + model.Residencies.Count + model.Fellowships.Count + model.Internships.Count
            + model.Publications.Count + model.Presentations.Count + model.Research.Count
            + model.Awards.Count + model.Achievements.Count + model.Memberships.Count
            + model.Committees.Count + model.CommunityActivities.Count + model.Volunteers.Count;

        return model;

        // Scoped to the clinician, not to the document: rows the clinician entered by hand belong
        // on their CV too, and they carry no document id at all.
        Task<List<T>> Load<T>(DbSet<T> set) where T : class
            => set.AsNoTracking()
                .Where(x => EF.Property<Guid>(x, "ClinicianId") == clinicianId)
                .OrderBy(x => EF.Property<int>(x, "SortOrder"))
                .ToListAsync();
    }

    private DbEntity.State? ResolveState(string name)
    {
        var resolver = _serviceConfiguration.StateResolver;
        return resolver.Resolve(name)
            ?? resolver.All.FirstOrDefault(x => string.Equals(x.Name, name, StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>Lower-cased and dot-prefixed, which is the form <c>IResumeDocumentParser</c> matches.</summary>
    private static string NormalizeExtension(string fileName)
    {
        var extension = Path.GetExtension(fileName ?? string.Empty).Trim().ToLowerInvariant();
        if (string.IsNullOrEmpty(extension)) return string.Empty;
        return extension.StartsWith('.') ? extension : "." + extension;
    }

    private static string? Truncate(string? value, int maxLength)
        => string.IsNullOrWhiteSpace(value) ? null : value.Length <= maxLength ? value : value[..maxLength];

    /// <summary>
    /// The caller as a clinician. A facility user's token on these routes is a 403 — the routes are
    /// role-gated above, and this is the second lock.
    /// </summary>
    private Guid GetCallerClinicianId()
    {
        var userId = _userContextService.UserId;
        if (userId == Guid.Empty) throw new ForbiddenException();
        return userId;
    }
}
