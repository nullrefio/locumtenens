using System.ComponentModel.DataAnnotations;

namespace Nullref.LocumTenens.DataStorage.Services.Core.Features.ClinicianCredential.Models;

/// <summary>
/// A credentialing document upload: the bytes plus the two facts the row needs.
/// </summary>
/// <remarks>
/// <para>
/// The bytes travel on the model as a <c>byte[]</c> rather than as an <c>IFormFile</c> or a
/// <see cref="Stream"/>, matching <c>UploadClinicianDocumentModel</c> in the
/// <c>ClinicianDocument</c> slice: the service layer carries no dependency on ASP.NET Core, the
/// same rule that keeps <c>HttpContext</c> out of every other service, and the controller's
/// <c>RequestSizeLimit</c> is what stops it buffering something enormous.
/// </para>
/// <para>
/// <see cref="DocumentType"/> may not be <see cref="DocumentTypeConstants.Resume"/>.
/// A resume goes through <c>ClinicianDocumentService</c>, which stores it, marks it current and
/// runs the parser over it; accepting one here would store a resume that no parse ever saw and
/// leave the clinician with a CV page that is silently a version behind.
/// </para>
/// </remarks>
public class UploadCredentialDocumentModel : IValidatableObject
{
    [Required]
    public DocumentTypeConstants DocumentType { get; set; }

    [Required]
    [MaxLength(DbEntity.ClinicianDocument.MaxLengthValues.FileName)]
    [AutoTrim]
    public string FileName { get; set; }

    [MaxLength(DbEntity.ClinicianDocument.MaxLengthValues.ContentType)]
    [AutoTrim]
    public string? ContentType { get; set; }

    [Required]
    public byte[] Content { get; set; }

    IEnumerable<ValidationResult> IValidatableObject.Validate(ValidationContext validationContext)
    {
        if (DocumentType == DocumentTypeConstants.Resume)
            yield return new ValidationResult(
                CredentialDocumentRules.ResumeMessage,
                [nameof(DocumentType)]);

        if (!Enum.IsDefined(DocumentType))
            yield return new ValidationResult(
                "That is not a document type this platform stores.",
                [nameof(DocumentType)]);

        if (Content is null || Content.Length == 0)
            yield return new ValidationResult("The uploaded file is empty.", [nameof(Content)]);

        else if (Content.Length > DbEntity.ClinicianDocument.MaxLengthValues.ContentBytes)
            yield return new ValidationResult(CredentialDocumentRules.MaxSizeMessage, [nameof(Content)]);

        if (!CredentialDocumentRules.IsAllowedFileName(FileName))
            yield return new ValidationResult(CredentialDocumentRules.AllowedExtensionsMessage, [nameof(FileName)]);
    }
}

/// <summary>
/// What a credentialing document is allowed to be. Checked on the model so it holds for every
/// caller, and again at the API boundary so an oversized upload becomes a 400 before the request
/// body is buffered.
/// </summary>
/// <remarks>
/// The list is what a credentialing packet actually arrives as: PDFs from a state board, and
/// phone photographs of a certificate. Office formats are not here on purpose — a W-9 or a license
/// scan is a finished document, and a <c>.docx</c> is an invitation to send an editable one.
/// </remarks>
public static class CredentialDocumentRules
{
    public static readonly string[] AllowedExtensions = [".pdf", ".png", ".jpg", ".jpeg", ".heic", ".tif", ".tiff"];

    public const string ResumeMessage =
        "A resume is uploaded on the CV page, where it is parsed into your profile.";

    public static string AllowedExtensionsMessage =>
        $"A document must be one of: {string.Join(", ", AllowedExtensions)}.";

    public static string MaxSizeMessage =>
        $"A document may be at most {DbEntity.ClinicianDocument.MaxLengthValues.ContentBytes / (1024 * 1024)} MB.";

    /// <summary>
    /// The extension of <paramref name="fileName"/>, lower-cased and dot-prefixed — the form
    /// <c>ClinicianDocument.FileExtension</c> stores and the form the allow-list is written in.
    /// </summary>
    public static string Extension(string? fileName)
        => string.IsNullOrWhiteSpace(fileName)
            ? string.Empty
            : Path.GetExtension(fileName).ToLowerInvariant();

    public static bool IsAllowedFileName(string? fileName)
        => AllowedExtensions.Contains(Extension(fileName));
}
