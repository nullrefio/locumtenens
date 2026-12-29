using System.Diagnostics;
using System.Net;
using System.Net.Mime;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using Nullref.Common.Logging;
using Nullref.Common.ModelBases.Exceptions;
using Nullref.LocumTenens.WebsiteApi.Controllers;

namespace Nullref.LocumTenens.WebsiteApi.Exceptions;

/// <summary>
/// Turns the service layer's domain exceptions into HTTP status codes, so no service ever has to
/// know it is being called over HTTP. Anything not caught here reaches the default handler and
/// becomes a 500.
/// </summary>
/// <remarks>
/// The mapping is the API's contract as much as any route is:
/// <c>EntityNotFoundException</c> → 404, <c>ForbiddenException</c> → 403,
/// <c>UnauthorizedException</c> → 401, <c>EntityInUseException</c>/<c>EntityExistsException</c> →
/// 409, <c>RequestValidationException</c> → 422 with per-field errors,
/// <c>InvalidTokenException</c> → 423, <see cref="BadRequestException"/> → 400, anything else → 500.
/// </remarks>
public sealed class ExceptionHandlerMiddleware : LoggerContainer
{
    private static readonly JsonSerializerOptions SerializerOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };

    private readonly RequestDelegate _next;
    private readonly IDictionary<int, ClientErrorData> _clientErrorMapping;

    public ExceptionHandlerMiddleware(RequestDelegate next, ILoggerFactory loggerFactory, IOptions<ApiBehaviorOptions> options)
        : base(loggerFactory)
    {
        _next = next;
        ArgumentNullException.ThrowIfNull(options.Value.ClientErrorMapping);
        _clientErrorMapping = options.Value.ClientErrorMapping;
    }

    public async Task InvokeAsync(HttpContext context)
    {
        try
        {
            await _next(context);
        }
        catch (EntityNotFoundException e)
        {
            await ProcessException(context, e, HttpStatusCode.NotFound);
        }
        catch (EntityInUseException e)
        {
            await ProcessConflict(context, e);
        }
        catch (EntityExistsException e)
        {
            await ProcessConflict(context, new EntityInUseException(e.Message));
        }
        catch (RequestValidationException e)
        {
            await ProcessValidation(context, e);
        }
        catch (UnauthorizedException e)
        {
            await ProcessException(context, e, HttpStatusCode.Unauthorized);
        }
        catch (UnauthorizedAccessException e)
        {
            await ProcessException(context, e, HttpStatusCode.Unauthorized);
        }
        catch (ForbiddenException e)
        {
            await ProcessException(context, e, HttpStatusCode.Forbidden);
        }
        catch (InvalidTokenException e)
        {
            // 423 Locked: the client treats it as "sign in again" (standards.md §17).
            await ProcessException(context, e, HttpStatusCode.Locked);
        }
        catch (BadRequestException e)
        {
            await ProcessMessage(context, e, HttpStatusCode.BadRequest);
        }
        catch (Exception e)
        {
            await ProcessException(context, e, HttpStatusCode.InternalServerError);
        }
    }

    private Task ProcessConflict(HttpContext context, EntityInUseException exception)
        => ProcessMessage(context, exception, HttpStatusCode.Conflict);

    private Task ProcessValidation(HttpContext context, RequestValidationException exception)
    {
        _logger.LogDebug(exception, "{ExceptionType} mapped to an error response", exception.GetType().Name);
        context.Response.StatusCode = (int)HttpStatusCode.UnprocessableEntity;
        return WriteJsonResponse(context, new UnprocessableEntityResponseModel
        {
            Title = _clientErrorMapping[context.Response.StatusCode]?.Title,
            Type = _clientErrorMapping[context.Response.StatusCode]?.Link,
            Status = context.Response.StatusCode,
            TraceId = Activity.Current?.Id ?? context.TraceIdentifier,
            Errors = exception.Errors,
        });
    }

    /// <summary>
    /// For the statuses whose message is meant for the user — "you have already applied to this
    /// job", "that email address is taken". A 403 or a 404 deliberately does not carry one.
    /// </summary>
    private Task ProcessMessage(HttpContext context, Exception exception, HttpStatusCode statusCode)
    {
        _logger.LogDebug(exception, "{ExceptionType} mapped to an error response", exception.GetType().Name);
        if (!context.Response.HasStarted)
            context.Response.StatusCode = (int)statusCode;

        return WriteJsonResponse(context, new ErrorMessageResponseModel
        {
            Title = _clientErrorMapping[context.Response.StatusCode]?.Title,
            Type = _clientErrorMapping[context.Response.StatusCode]?.Link,
            Status = context.Response.StatusCode,
            TraceId = Activity.Current?.Id ?? context.TraceIdentifier,
            ErrorMessage = exception.Message,
        });
    }

    private Task ProcessException(HttpContext context, Exception exception, HttpStatusCode statusCode)
    {
        if (statusCode == HttpStatusCode.InternalServerError)
            _logger.LogError(exception, "Unhandled {ExceptionType}", exception.GetType().Name);
        else
            _logger.LogDebug(exception, "{ExceptionType} mapped to an error response", exception.GetType().Name);

        if (!context.Response.HasStarted)
            context.Response.StatusCode = (int)statusCode;

        return WriteJsonResponse(context, new ValidationResponseModel
        {
            Title = _clientErrorMapping[context.Response.StatusCode]?.Title,
            Type = _clientErrorMapping[context.Response.StatusCode]?.Link,
            Status = context.Response.StatusCode,
            TraceId = Activity.Current?.Id ?? context.TraceIdentifier,
        });
    }

    private static Task WriteJsonResponse<T>(HttpContext context, T body)
    {
        context.Response.ContentType = MediaTypeNames.Application.Json;
        return context.Response.WriteAsync(JsonSerializer.Serialize(body, SerializerOptions));
    }
}

public static class ExceptionHandlerMiddlewareExtensions
{
    public static IApplicationBuilder ConfigureExceptionHandler(this IApplicationBuilder app)
        => app.UseMiddleware<ExceptionHandlerMiddleware>();
}
