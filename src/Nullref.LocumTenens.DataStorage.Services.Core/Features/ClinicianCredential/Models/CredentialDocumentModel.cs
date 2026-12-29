using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using NodaTime;

namespace Nullref.LocumTenens.DataStorage.Services.Core.Features.ClinicianCredential.Models;

/// <summary>
/// The metadata for one credentialing document on a clinician's profile — a license scan, a DEA
/// certificate, a W-9. The bytes are fetched one at a time through the existing
/// <c>ClinicianDocumentController</c> content route, which already knows how to stream them.
/// </summary>
/// <remarks>
/// <para>
/// This is a view of <c>clinician_document</c> and not of a second table. There is exactly one
/// document table in this schema, and this model is deliberately narrower than the
/// <c>ClinicianDocument</c> slice's own model: every parse field on that row —
/// <c>IsParsed</c>, <c>ParseWarnings</c>, <c>ParsedItemCount</c>, <c>PlainText</c> — is about the
/// resume path and is meaningless here, because a credential document is stored and never read
/// into.
/// </para>
/// <para>
/// <c>Content</c> is not on it, for the reason it is not on any list model: it is the file's
/// bytes, not a fact about the document, and a 10 MB blob on every row of a list is not a list.
/// </para>
/// </remarks>
[ReadOnly(true)]
public class CredentialDocumentModel : AbstractValidatableModel, IModel
{
    [Required]
    public Guid ClinicianDocumentId { get; internal set; }

    [Required]
    [EnumDataType(typeof(DocumentTypeConstants))]
    public DocumentTypeConstants DocumentType { get; internal set; }

    [Required]
    [MaxLength(DbEntity.ClinicianDocument.MaxLengthValues.FileName)]
    public string FileName { get; internal set; }

    [Required]
    [MaxLength(DbEntity.ClinicianDocument.MaxLengthValues.FileExtension)]
    public string FileExtension { get; internal set; }

    [MaxLength(DbEntity.ClinicianDocument.MaxLengthValues.ContentType)]
    public string? ContentType { get; internal set; }

    [Required]
    public long ByteCount { get; internal set; }

    /// <summary>
    /// The live document of its type. Uploading another of the same type moves the flag rather
    /// than deleting what was there, so a facility that already read a license scan still can.
    /// </summary>
    [Required]
    public bool IsCurrent { get; internal set; }

    [Required]
    [LocalDateTimeRange]
    public LocalDateTime UploadedTimestamp { get; internal set; }

    [System.Diagnostics.CodeAnalysis.ExcludeFromCodeCoverage]
    public override string ToString() => $"{DocumentType}: {FileName}";
}
