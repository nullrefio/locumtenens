using System.ComponentModel;
using System.ComponentModel.DataAnnotations;

namespace Nullref.LocumTenens.DataStorage.Services.Core.Features.ClinicianDocument.Models;

/// <summary>
/// A document's bytes, for the download endpoint. Kept apart from
/// <see cref="ClinicianDocumentModel"/> so that listing documents can never accidentally serialize
/// the blobs.
/// </summary>
[ReadOnly(true)]
public class ClinicianDocumentContentModel : AbstractValidatableModel, IModel
{
    [Required]
    public byte[] Content { get; internal set; }

    [Required]
    [MaxLength(DbEntity.ClinicianDocument.MaxLengthValues.FileName)]
    public string FileName { get; internal set; }

    [Required]
    [MaxLength(DbEntity.ClinicianDocument.MaxLengthValues.ContentType)]
    public string ContentType { get; internal set; }

    [System.Diagnostics.CodeAnalysis.ExcludeFromCodeCoverage]
    public override string ToString() => FileName;
}
