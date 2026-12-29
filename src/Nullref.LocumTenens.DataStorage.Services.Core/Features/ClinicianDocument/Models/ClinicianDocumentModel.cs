using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using NodaTime;

namespace Nullref.LocumTenens.DataStorage.Services.Core.Features.ClinicianDocument.Models;

/// <summary>
/// One uploaded document and how its parse went. Metadata only — the bytes come back from the
/// content endpoint, so a list of documents is not a list of megabytes.
/// </summary>
[ReadOnly(true)]
public class ClinicianDocumentModel : AbstractValidatableModel, IModel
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

    /// <summary>The document of its type that is live for this clinician.</summary>
    [Required]
    public bool IsCurrent { get; internal set; }

    [Required]
    public bool IsParsed { get; internal set; }

    [LocalDateTimeRange]
    public LocalDateTime? ParsedTimestamp { get; internal set; }

    [Required]
    public bool UsedOcr { get; internal set; }

    /// <summary>
    /// How many rows the parse produced across every section. Zero on a document that parsed
    /// without error is the tell that the file was a scan, or a layout the parser could not read.
    /// </summary>
    [Required]
    public int ParsedItemCount { get; internal set; }

    /// <summary>
    /// Anything that went wrong without failing the parse. An empty section on a document with
    /// warnings means "not extracted", not "not present" — the UI says so rather than telling
    /// someone their CV has no work history.
    /// </summary>
    [Required]
    public List<string> ParseWarnings { get; internal set; } = [];

    [Required]
    [LocalDateTimeRange]
    public LocalDateTime UploadedTimestamp { get; internal set; }

    [System.Diagnostics.CodeAnalysis.ExcludeFromCodeCoverage]
    public override string ToString() => FileName;
}
