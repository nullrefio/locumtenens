using System.ComponentModel.DataAnnotations;

namespace Nullref.LocumTenens.DataStorage.Services.Core.Features.ClinicianDocument.Models;

/// <summary>
/// An uploaded file, already read into memory by the controller.
/// </summary>
/// <remarks>
/// The service layer takes bytes rather than an <c>IFormFile</c> so that it carries no dependency
/// on ASP.NET Core — the same rule that keeps <c>HttpContext</c> out of every other service here.
/// The controller is what turns a multipart part into this.
/// </remarks>
public class UploadClinicianDocumentModel : IValidatableObject
{
    [Required]
    [MaxLength(DbEntity.ClinicianDocument.MaxLengthValues.FileName)]
    [AutoTrim]
    public string FileName { get; set; }

    [MaxLength(DbEntity.ClinicianDocument.MaxLengthValues.ContentType)]
    [AutoTrim]
    public string? ContentType { get; set; }

    [Required]
    public byte[] Content { get; set; }

    /// <summary>
    /// What this file is. Only <see cref="DocumentTypeConstants.Resume"/> is accepted
    /// today; the enum exists so the next type does not need a second upload path.
    /// </summary>
    public DocumentTypeConstants DocumentType { get; set; } = DocumentTypeConstants.Resume;

    IEnumerable<ValidationResult> IValidatableObject.Validate(ValidationContext validationContext)
    {
        if (Content is null || Content.Length == 0)
        {
            yield return new ValidationResult("The file is empty.", [nameof(Content)]);
            yield break;
        }

        if (Content.Length > DbEntity.ClinicianDocument.MaxLengthValues.ContentBytes)
        {
            var mb = DbEntity.ClinicianDocument.MaxLengthValues.ContentBytes / (1024 * 1024);
            yield return new ValidationResult($"The file is larger than {mb} MB.", [nameof(Content)]);
        }

        // Extension, not MIME type: browsers disagree about what a .doc is, and the parser itself
        // dispatches on the extension. A file with none cannot be routed at all.
        if (string.IsNullOrWhiteSpace(Path.GetExtension(FileName)))
            yield return new ValidationResult("The file name has no extension.", [nameof(FileName)]);
    }
}
