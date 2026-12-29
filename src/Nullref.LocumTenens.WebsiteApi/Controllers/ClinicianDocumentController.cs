using System.Net.Mime;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Nullref.LocumTenens.DataStorage.Services.Core.Features.Auth.Services;
using Nullref.LocumTenens.DataStorage.Services.Core.Features.ClinicianDocument.Commands;
using Nullref.LocumTenens.DataStorage.Services.Core.Features.ClinicianDocument.Models;
using Nullref.LocumTenens.DataStorage.Services.Core.Features.ClinicianDocument.Queries;
using Nullref.LocumTenens.DataStorage.Services.Core.Features.ClinicianDocument.Services;
using Swashbuckle.AspNetCore.Annotations;

namespace Nullref.LocumTenens.WebsiteApi.Controllers;

/// <summary>
/// The clinician's uploaded documents — today, their resume — and the structured data parsed out
/// of them.
/// </summary>
/// <remarks>
/// <para>
/// Self-only, like <see cref="ClinicianController"/>: no route takes a clinician id, and the caller
/// is the bearer token. There is deliberately no facility-side route here. A facility reads an
/// applicant through the application they received, and a document endpoint keyed on a clinician id
/// would be a way to read any clinician's CV without one.
/// </para>
/// <para>
/// The upload is the one action in this API that is not JSON. It takes a multipart file part
/// rather than a base64 body because base64 inflates a 5 MB CV to 6.7 MB and forces the whole
/// thing through the JSON parser; <see cref="AppControllerBase"/>'s <c>Consumes</c> is overridden
/// on that action alone.
/// </para>
/// </remarks>
[Route($"api/v{{version:apiVersion}}/{ControllerMainPath}")]
[Authorize(Roles = TokenService.ClinicianRole)]
public class ClinicianDocumentController(IMediator mediator)
    : AppControllerBase(mediator)
{
    internal const string ControllerMainPath = "clinician-document";
    internal const string ResumePath = "resume";
    internal const string ResumeParsedPath = "resume/parsed";
    internal const string DocumentPath = "{clinicianDocumentId:guid}";
    internal const string ContentPath = "{clinicianDocumentId:guid}/content";
    internal const string ReparsePath = "{clinicianDocumentId:guid}/reparse";

    [SwaggerOperation(Summary = "Gets the caller's uploaded documents, newest and current first")]
    [HttpGet]
    public async Task<ActionResult<ListItemsModel<ClinicianDocumentModel>>> GetDocuments()
        => Ok(await _mediator.Send(new GetDocumentsClinicianDocumentQuery()));

    [SwaggerOperation(Summary = "Gets the structured data parsed from the caller's current resume")]
    [HttpGet(ResumeParsedPath)]
    public async Task<ActionResult<ParsedResumeModel>> GetParsedResume()
        => Ok(await _mediator.Send(new GetParsedResumeClinicianDocumentQuery()));

    /// <remarks>
    /// Returns the parsed result rather than 204, because the whole point of the upload is what
    /// came out of the document — a client that had to follow up with a second request would show
    /// the clinician a blank page in between.
    /// </remarks>
    [SwaggerOperation(Summary = "Uploads a resume, stores it and parses it into the structured tables")]
    [HttpPost(ResumePath)]
    [Consumes("multipart/form-data")]
    [RequestSizeLimit(DbEntity.ClinicianDocument.MaxLengthValues.ContentBytes)]
    public async Task<ActionResult<ParsedResumeModel>> CreateResume([Required] IFormFile file)
    {
        if (file is null || file.Length == 0)
            return BadRequest(new { errorMessage = "No file was uploaded." });

        // Read here rather than in the service: the service layer takes bytes so that it carries no
        // dependency on ASP.NET Core, the same rule that keeps HttpContext out of every other
        // service. RequestSizeLimit above is what stops this buffering something enormous.
        using var stream = new MemoryStream();
        await file.CopyToAsync(stream);

        return Ok(await _mediator.Send(new UploadDocumentClinicianDocumentCommand(new UploadClinicianDocumentModel
        {
            FileName = Path.GetFileName(file.FileName),
            ContentType = file.ContentType,
            Content = stream.ToArray(),
            DocumentType = DocumentTypeConstants.Resume,
        })));
    }

    [SwaggerOperation(Summary = "Downloads a document's original bytes")]
    [HttpGet(ContentPath)]
    [Produces(MediaTypeNames.Application.Octet)]
    public async Task<IActionResult> GetContent([FromRoute][Required] Guid clinicianDocumentId)
    {
        var content = await _mediator.Send(new GetDocumentContentClinicianDocumentQuery(clinicianDocumentId));
        return File(content.Content, content.ContentType, content.FileName);
    }

    [SwaggerOperation(Summary = "Re-runs the parser over a document already stored")]
    [HttpPut(ReparsePath)]
    public async Task<ActionResult<ParsedResumeModel>> UpdateReparse([FromRoute][Required] Guid clinicianDocumentId)
        => Ok(await _mediator.Send(new ReparseDocumentClinicianDocumentCommand(clinicianDocumentId)));

    [SwaggerOperation(Summary = "Deletes a document and everything parsed out of it")]
    [HttpDelete(DocumentPath)]
    public async Task<ActionResult> DeleteDocument([FromRoute][Required] Guid clinicianDocumentId)
    {
        await _mediator.Send(new DeleteDocumentClinicianDocumentCommand(clinicianDocumentId));
        return NoContent();
    }
}
