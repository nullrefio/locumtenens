using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.Mvc.Routing;
using Nullref.Common.ModelBases.Models;
using Nullref.LocumTenens.WebsiteApi.Controllers;
using Swashbuckle.AspNetCore.Annotations;
using static Nullref.LocumTenens.WebsiteApi.ValidatorTests.Assemblies;

namespace Nullref.LocumTenens.WebsiteApi.ValidatorTests;

/// <summary>standards.md §15–§16, enforced.</summary>
public class ControllerConventionTests
{
    [Fact]
    public void EveryAction_HasASwaggerSummary()
        => AssertNone(Actions.Where(m => m.GetCustomAttribute<SwaggerOperationAttribute>()?.Summary is not { Length: > 0 }).Select(Name),
            "Actions without [SwaggerOperation(Summary = ...)]");

    /// <summary>
    /// This platform authorizes by role (<c>[Authorize(Roles = ...)]</c>) and seat role in the
    /// service layer rather than by a <c>PermissionConstants</c> enum (a recorded deviation), so the
    /// rule enforced here is its equivalent: every action states its access decision explicitly —
    /// <c>[Authorize]</c> or <c>[AllowAnonymous]</c> on the action or its controller.
    /// </summary>
    [Fact]
    public void EveryAction_StatesItsAccessDecision()
        => AssertNone(Actions.Where(m =>
                !m.GetCustomAttributes<AuthorizeAttribute>().Any() && m.GetCustomAttribute<AllowAnonymousAttribute>() is null
                && !m.DeclaringType!.GetCustomAttributes<AuthorizeAttribute>(true).Any() && m.DeclaringType.GetCustomAttribute<AllowAnonymousAttribute>(true) is null)
            .Select(Name), "Actions with no [Authorize]/[AllowAnonymous]");

    [Fact]
    public void NoController_MixesClassLevelAllowAnonymousWithAuthorizeActions()
        => AssertNone(ControllerTypes.Where(t => t.GetCustomAttribute<AllowAnonymousAttribute>() is not null
                && t.GetMethods().Any(m => m.GetCustomAttributes<AuthorizeAttribute>().Any()))
            .Select(t => t.Name), "Controllers with class-level [AllowAnonymous] and [Authorize] actions (ASP0026)");

    /// <summary>
    /// Two deliberate exceptions, both recorded in WebsiteApi/AGENTS.md: an optional query value
    /// with a C# default (<c>[FromQuery] int take = 8</c>) is not <c>[Required]</c> — on a
    /// top-level parameter that makes ASP.NET Core 400 the request when the key is absent — and an
    /// <c>IFormFile</c> carries no <c>[FromForm]</c>, which Swashbuckle 6 cannot describe (the form
    /// binding is inferred).
    /// </summary>
    [Fact]
    public void EveryParameter_IsRequired_AndHasABindingSource()
        => AssertNone(Actions.SelectMany(m => m.GetParameters()
                .Where(p => (p.GetCustomAttribute<RequiredAttribute>() is null && !(p.HasDefaultValue && p.GetCustomAttribute<FromQueryAttribute>() is not null))
                    || (p.GetCustomAttributes().OfType<IBindingSourceMetadata>().FirstOrDefault() is null && p.ParameterType != typeof(IFormFile)))
                .Select(p => $"{Name(m)}({p.Name})")),
            "Action parameters missing [Required] or a [From*] attribute");

    [Fact]
    public void ReferenceTypeParameters_AreModels()
        => AssertNone(Actions.SelectMany(m => m.GetParameters()
                .Where(p => !p.ParameterType.IsValueType && p.ParameterType != typeof(string) && p.ParameterType != typeof(IFormFile)
                    && !typeof(IModel).IsAssignableFrom(p.ParameterType) && !typeof(ISearchCriteria).IsAssignableFrom(p.ParameterType))
                .Select(p => $"{Name(m)}({p.Name}: {p.ParameterType.Name})")),
            "Reference-type parameters that are not IModel/ISearchCriteria");

    [Fact]
    public void SearchCriteria_AreBoundFromQuery()
        => AssertNone(Actions.SelectMany(m => m.GetParameters()
                .Where(p => typeof(ISearchCriteria).IsAssignableFrom(p.ParameterType) && p.GetCustomAttribute<FromQueryAttribute>() is null)
                .Select(p => $"{Name(m)}({p.Name})")),
            "ISearchCriteria parameters not bound [FromQuery]");

    [Fact]
    public void FromBody_IsNeverOnAGet_AndOnlyOnReferenceTypes()
        => AssertNone(Actions.SelectMany(m => m.GetParameters()
                .Where(p => p.GetCustomAttribute<FromBodyAttribute>() is not null
                    && (m.GetCustomAttribute<HttpGetAttribute>() is not null || p.ParameterType.IsValueType))
                .Select(p => $"{Name(m)}({p.Name})")),
            "[FromBody] on a GET or on a value type");

    [Fact]
    public void ActionNames_MatchTheirVerb()
    {
        static string[] Allowed(MethodInfo m) => m.GetCustomAttribute<HttpMethodAttribute>()!.HttpMethods.First() switch
        {
            "GET" => ["Get"],
            "POST" => ["Create", "Queue", "Execute", "Upload"],
            "PUT" => ["Update", "Execute"],
            "PATCH" => ["Update", "Execute"],
            "DELETE" => ["Delete"],
            _ => [],
        };
        AssertNone(Actions.Where(m => !Allowed(m).Any(p => m.Name.StartsWith(p, StringComparison.Ordinal))).Select(m => $"{Name(m)} [{m.GetCustomAttribute<HttpMethodAttribute>()!.HttpMethods.First()}]"),
            "Action names whose prefix does not match the HTTP verb");
    }

    [Fact]
    public void DefaultApiResponses_CoverEveryAction()
        => DefaultApiResponses.CheckControllerActions(Api);

    [Fact]
    public void NoReturnActions_ReturnAPlainActionResult()
        => AssertNone(Actions.Where(m => m.Name.EndsWith("NoReturn") && m.ReturnType != typeof(Task<ActionResult>)).Select(Name),
            "*NoReturn actions not returning Task<ActionResult>");

    [Fact]
    public void RoutePathConstants_AreLowercase()
        => AssertNone(ControllerTypes.SelectMany(t => t.GetFields(BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public)
                .Where(f => f.IsLiteral && f.FieldType == typeof(string) && f.Name.EndsWith("Path"))
                .Select(f => (Field: $"{t.Name}.{f.Name}", Value: (string)f.GetRawConstantValue()!))
                // route-parameter names inside {...} keep their C# casing; only the literal segments are checked
                .Where(x => System.Text.RegularExpressions.Regex.Replace(x.Value, @"\{[^}]*\}", "") is var lit && lit != lit.ToLowerInvariant())
                .Select(x => $"{x.Field} = \"{x.Value}\"")),
            "Route path constants with upper-case segments");

    [Fact]
    public void Controllers_OnlyTakeTheLoggerAndTheMediator()
        => AssertNone(ControllerTypes.SelectMany(t => t.GetConstructors().SelectMany(c => c.GetParameters())
                .Where(p => p.ParameterType != typeof(Microsoft.Extensions.Logging.ILoggerFactory) && p.ParameterType != typeof(MediatR.IMediator))
                .Select(p => $"{t.Name}({p.ParameterType.Name} {p.Name})")),
            "Controllers injecting something other than ILoggerFactory/IMediator (standards.md §14: controllers never call services directly)");
}
