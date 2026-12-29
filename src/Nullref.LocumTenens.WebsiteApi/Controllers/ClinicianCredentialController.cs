using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Nullref.LocumTenens.DataStorage.Services.Core.Features.Auth.Services;
using Nullref.LocumTenens.DataStorage.Services.Core.Features.Clinician.Models;
using Nullref.LocumTenens.DataStorage.Services.Core.Features.ClinicianCredential.Commands;
using Nullref.LocumTenens.DataStorage.Services.Core.Features.ClinicianCredential.Models;
using Nullref.LocumTenens.DataStorage.Services.Core.Features.ClinicianCredential.Queries;
using Nullref.LocumTenens.DataStorage.Services.Core.Features.ClinicianCredential.Services;
using Swashbuckle.AspNetCore.Annotations;

namespace Nullref.LocumTenens.WebsiteApi.Controllers;

/// <summary>
/// A clinician's licenses, references and credentialing documents, the profile-completeness meter
/// that counts them, and the one narrow window a facility gets onto an applicant's credentials.
/// </summary>
/// <remarks>
/// <para>
/// This is its own controller rather than more actions on <see cref="ClinicianController"/>:
/// sixteen actions over a separate service and a separate concern would have doubled the size of a
/// controller that is already the clinician's account <i>and</i> their job actions. It sits on its
/// own path for the same reason — there is no route here that could ever be confused with
/// <c>clinician/{something}</c>.
/// </para>
/// <para>
/// <b>Every route is built out of the <c>internal const</c> fields below and nothing else.</b> No
/// action carries a literal segment of its own. the therapy board's equivalent controller had its
/// path in one place and the generated client's <c>openapi.json</c> had it in another, and the two
/// disagreed; a path that exists once cannot disagree with itself, and a rename is one edit that
/// the tests and the generated client both follow.
/// </para>
/// <para>
/// Every clinician-side action is self-only and carries no clinician id: the caller is the bearer
/// token, read inside <c>ClinicianCredentialService</c>. The single facility read takes a clinician
/// id because it is about somebody else, and the rule that governs it — verified licenses and
/// responded references only, and only for a clinician who has applied to one of the caller's own
/// postings — lives in the service, not here. The role attributes are only the coarse gate.
/// </para>
/// <para>
/// Uploading a document is the one action here that is not JSON, and it deliberately does
/// <b>not</b> accept a resume: a resume goes to <c>ClinicianDocumentController</c>, which parses
/// it. Nothing on this controller runs the parser.
/// </para>
/// </remarks>
[Route($"api/v{{version:apiVersion}}/{ControllerMainPath}")]
public class ClinicianCredentialController(IMediator mediator)
    : AppControllerBase(mediator)
{
    internal const string ControllerMainPath = "clinician-credential";

    internal const string LicensePath = "license";
    internal const string LicenseItemPath = LicensePath + "/{licenseId:guid}";

    internal const string ReferencePath = "reference";
    internal const string ReferenceItemPath = ReferencePath + "/{referenceId:guid}";
    internal const string RequestAction = "request";
    internal const string ReferenceRequestPath = ReferenceItemPath + "/" + RequestAction;

    internal const string DocumentPath = "document";
    internal const string DocumentItemPath = DocumentPath + "/{clinicianDocumentId:guid}";

    internal const string ProfileCompletenessPath = "profile-completeness";
    internal const string ApplicantPath = "applicant/{clinicianId:guid}";

    [SwaggerOperation(Summary = "Gets the caller's licenses, the ones they entered before the ones read off their CV")]
    [HttpGet(LicensePath)]
    [Authorize(Roles = TokenService.ClinicianRole)]
    public async Task<ActionResult<ListItemsModel<ClinicianLicenseModel>>> GetLicenses()
        => Ok(await _mediator.Send(new GetLicensesClinicianCredentialQuery()));

    [SwaggerOperation(Summary = "Gets one of the caller's licenses")]
    [HttpGet(LicenseItemPath)]
    [Authorize(Roles = TokenService.ClinicianRole)]
    public async Task<ActionResult<ClinicianLicenseModel>> GetLicense([FromRoute][Required] Guid licenseId)
        => Ok(await _mediator.Send(new GetLicenseClinicianCredentialQuery(licenseId)));

    [SwaggerOperation(Summary = "Adds a license to the caller's profile (one per state and discipline — a renewal is an edit)")]
    [HttpPost(LicensePath)]
    [Authorize(Roles = TokenService.ClinicianRole)]
    public async Task<ActionResult<ClinicianLicenseModel>> CreateLicense(
        [FromBody][Required] CreateClinicianLicenseModel model)
        => Ok(await _mediator.Send(new CreateLicenseClinicianCredentialCommand(model)));

    [SwaggerOperation(Summary = "Updates one of the caller's licenses; editing a license read off a CV makes it theirs, and changing what a verification checked sends it back to Unverified")]
    [HttpPut(LicenseItemPath)]
    [Authorize(Roles = TokenService.ClinicianRole)]
    public async Task<ActionResult<ClinicianLicenseModel>> UpdateLicense(
        [FromRoute][Required] Guid licenseId,
        [FromBody][Required] UpdateClinicianLicenseModel model)
        => Ok(await _mediator.Send(new UpdateLicenseClinicianCredentialCommand(licenseId, model)));

    [SwaggerOperation(Summary = "Removes one of the caller's licenses")]
    [HttpDelete(LicenseItemPath)]
    [Authorize(Roles = TokenService.ClinicianRole)]
    public async Task<ActionResult> DeleteLicense([FromRoute][Required] Guid licenseId)
    {
        await _mediator.Send(new DeleteLicenseClinicianCredentialCommand(licenseId));
        return NoContent();
    }

    [SwaggerOperation(Summary = "Gets the referees the caller has named, plus any read off their CV")]
    [HttpGet(ReferencePath)]
    [Authorize(Roles = TokenService.ClinicianRole)]
    public async Task<ActionResult<ListItemsModel<ClinicianReferenceModel>>> GetReferences()
        => Ok(await _mediator.Send(new GetReferencesClinicianCredentialQuery()));

    [SwaggerOperation(Summary = "Gets one of the caller's referees")]
    [HttpGet(ReferenceItemPath)]
    [Authorize(Roles = TokenService.ClinicianRole)]
    public async Task<ActionResult<ClinicianReferenceModel>> GetReference([FromRoute][Required] Guid referenceId)
        => Ok(await _mediator.Send(new GetReferenceClinicianCredentialQuery(referenceId)));

    [SwaggerOperation(Summary = "Names a referee on the caller's profile")]
    [HttpPost(ReferencePath)]
    [Authorize(Roles = TokenService.ClinicianRole)]
    public async Task<ActionResult<ClinicianReferenceModel>> CreateReference(
        [FromBody][Required] CreateClinicianReferenceModel model)
        => Ok(await _mediator.Send(new CreateReferenceClinicianCredentialCommand(model)));

    [SwaggerOperation(Summary = "Updates one of the caller's referees; editing one read off a CV makes it theirs")]
    [HttpPut(ReferenceItemPath)]
    [Authorize(Roles = TokenService.ClinicianRole)]
    public async Task<ActionResult<ClinicianReferenceModel>> UpdateReference(
        [FromRoute][Required] Guid referenceId,
        [FromBody][Required] UpdateClinicianReferenceModel model)
        => Ok(await _mediator.Send(new UpdateReferenceClinicianCredentialCommand(referenceId, model)));

    [SwaggerOperation(Summary = "Asks a referee for a reference and moves the record to Contacted")]
    [HttpPost(ReferenceRequestPath)]
    [Authorize(Roles = TokenService.ClinicianRole)]
    public async Task<ActionResult<ClinicianReferenceModel>> ExecuteReferenceRequest(
        [FromRoute][Required] Guid referenceId)
        => Ok(await _mediator.Send(new RequestReferenceClinicianCredentialCommand(referenceId)));

    [SwaggerOperation(Summary = "Removes one of the caller's referees")]
    [HttpDelete(ReferenceItemPath)]
    [Authorize(Roles = TokenService.ClinicianRole)]
    public async Task<ActionResult> DeleteReference([FromRoute][Required] Guid referenceId)
    {
        await _mediator.Send(new DeleteReferenceClinicianCredentialCommand(referenceId));
        return NoContent();
    }

    [SwaggerOperation(Summary = "Gets the caller's credentialing documents (metadata only — the bytes come from the document content route)")]
    [HttpGet(DocumentPath)]
    [Authorize(Roles = TokenService.ClinicianRole)]
    public async Task<ActionResult<ListItemsModel<CredentialDocumentModel>>> GetDocuments()
        => Ok(await _mediator.Send(new GetDocumentsClinicianCredentialQuery()));

    /// <remarks>
    /// The emptiness and size checks are here as well as on the model. At this boundary they turn
    /// a 20 MB upload into a 400 before the service has been asked for anything; on the model they
    /// are what makes the rule true no matter who calls it. The file is read into memory here for
    /// the same reason <c>ClinicianDocumentController</c> does it — the service layer takes bytes
    /// so that it carries no dependency on ASP.NET Core — and <c>RequestSizeLimit</c> is what stops
    /// this buffering something enormous.
    /// </remarks>
    [SwaggerOperation(Summary = "Uploads a credentialing document (multipart/form-data). The parser is never run: a resume is uploaded on the CV route instead")]
    [HttpPost(DocumentPath)]
    [Authorize(Roles = TokenService.ClinicianRole)]
    [Consumes("multipart/form-data")]
    [RequestSizeLimit(DbEntity.ClinicianDocument.MaxLengthValues.ContentBytes)]
    public async Task<ActionResult<CredentialDocumentModel>> CreateDocument(
        [Required] IFormFile file,
        [FromForm][Required] DocumentTypeConstants documentType)
    {
        if (file is null || file.Length == 0)
            return BadRequest(new { errorMessage = "No file was uploaded." });

        if (file.Length > DbEntity.ClinicianDocument.MaxLengthValues.ContentBytes)
            return BadRequest(new { errorMessage = CredentialDocumentRules.MaxSizeMessage });

        if (documentType == DocumentTypeConstants.Resume)
            return BadRequest(new { errorMessage = CredentialDocumentRules.ResumeMessage });

        using var stream = new MemoryStream();
        await file.CopyToAsync(stream);

        return Ok(await _mediator.Send(new UploadDocumentClinicianCredentialCommand(new UploadCredentialDocumentModel
        {
            DocumentType = documentType,
            FileName = Path.GetFileName(file.FileName),
            ContentType = file.ContentType,
            Content = stream.ToArray(),
        })));
    }

    [SwaggerOperation(Summary = "Deletes one of the caller's credentialing documents and the bytes behind it")]
    [HttpDelete(DocumentItemPath)]
    [Authorize(Roles = TokenService.ClinicianRole)]
    public async Task<ActionResult> DeleteDocument([FromRoute][Required] Guid clinicianDocumentId)
    {
        await _mediator.Send(new DeleteDocumentClinicianCredentialCommand(clinicianDocumentId));
        return NoContent();
    }

    /// <remarks>
    /// The meter lives on this controller rather than beside the profile because most of what it
    /// counts lives here: a verified license, a responded reference and a current resume are three
    /// of its twelve checks and 44 of its 100 points. It is recomputed on every call and stored
    /// nowhere.
    /// </remarks>
    [SwaggerOperation(Summary = "Gets the caller's profile-completeness percentage and the named gaps behind it, heaviest first")]
    [HttpGet(ProfileCompletenessPath)]
    [Authorize(Roles = TokenService.ClinicianRole)]
    public async Task<ActionResult<ProfileCompletenessModel>> GetProfileCompleteness()
        => Ok(await _mediator.Send(new GetProfileCompletenessClinicianCredentialQuery()));

    [SwaggerOperation(Summary = "Gets an applicant's verified licenses and responded references — only for a clinician who has applied to one of the calling facility's postings")]
    [HttpGet(ApplicantPath)]
    [Authorize(Roles = TokenService.FacilityRole)]
    public async Task<ActionResult<ApplicantCredentialModel>> GetApplicantCredentials(
        [FromRoute][Required] Guid clinicianId)
        => Ok(await _mediator.Send(new GetApplicantCredentialsClinicianCredentialQuery(clinicianId)));
}
