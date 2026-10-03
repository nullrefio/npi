using Microsoft.AspNetCore.Http;
using Swashbuckle.AspNetCore.Annotations;

namespace Nullref.NpiData.RestApi.ValidatorTests;

/// <summary>
/// Controller conventions (standards §15, §16): documentation, binding, naming and return shapes.
/// </summary>
public class ControllerValidationTests : ValidationBase
{
    private static readonly Type[] BindingSources =
    [
        typeof(FromBodyAttribute), typeof(FromFormAttribute), typeof(FromQueryAttribute),
        typeof(FromRouteAttribute), typeof(FromServicesAttribute),
    ];

    [Fact]
    public void Actions_AllHaveSwaggerOperation()
        => AssertNone(
            Actions.Where(x => x.GetCustomAttribute<SwaggerOperationAttribute>() is null).Select(Name),
            $"Actions missing [{nameof(SwaggerOperationAttribute)}]");

    [Fact]
    public void Actions_EveryParameterIsRequiredWithABindingSource()
    {
        var parameters = Actions.SelectMany(m => m.GetParameters().Select(p => (m, p))).ToList();
        AssertNone(
            parameters.Where(x => x.p.GetCustomAttribute<RequiredAttribute>() is null).Select(x => $"{Name(x.m)}({x.p.Name}) is missing [Required]"),
            "Parameters missing [Required]");
        AssertNone(
            parameters.Where(x => !x.p.GetCustomAttributes().Any(a => BindingSources.Contains(a.GetType()))).Select(x => $"{Name(x.m)}({x.p.Name}) has no [From*] attribute"),
            "Parameters missing a binding source");
    }

    [Fact]
    public void Actions_ReferenceTypeParametersAreModels()
        => AssertNone(
            Actions.SelectMany(m => m.GetParameters().Select(p => (m, p)))
                .Where(x => !x.p.ParameterType.IsValueType && x.p.ParameterType != typeof(string))
                .Where(x => !typeof(IModel).IsAssignableFrom(x.p.ParameterType) && !typeof(ISearchCriteria).IsAssignableFrom(x.p.ParameterType))
                .Where(x => x.p.ParameterType != typeof(IFormFile))
                .Select(x => $"{Name(x.m)}({x.p.Name}): {x.p.ParameterType.Name}"),
            "Reference-type parameters must implement IModel or ISearchCriteria");

    [Fact]
    public void Actions_SearchCriteriaParametersBindFromQuery()
        => AssertNone(
            Actions.SelectMany(m => m.GetParameters().Select(p => (m, p)))
                .Where(x => typeof(ISearchCriteria).IsAssignableFrom(x.p.ParameterType) && x.p.GetCustomAttribute<FromQueryAttribute>() is null)
                .Select(x => $"{Name(x.m)}({x.p.Name})"),
            "ISearchCriteria parameters must be [FromQuery]");

    [Fact]
    public void Actions_FromBodyIsNeverOnGetAndOnlyOnReferenceTypes()
    {
        var bodies = Actions.SelectMany(m => m.GetParameters().Select(p => (m, p)))
            .Where(x => x.p.GetCustomAttribute<FromBodyAttribute>() is not null)
            .ToList();
        AssertNone(
            bodies.Where(x => x.m.GetCustomAttribute<HttpGetAttribute>() is not null).Select(x => Name(x.m)),
            "GET actions cannot take [FromBody]");
        AssertNone(
            bodies.Where(x => x.p.ParameterType.IsValueType).Select(x => $"{Name(x.m)}({x.p.Name})"),
            "[FromBody] parameters must be reference types");
    }

    [Theory]
    [InlineData(typeof(HttpGetAttribute), "Get")]
    [InlineData(typeof(HttpPostAttribute), "Create,Queue,Execute,Upload")]
    [InlineData(typeof(HttpPutAttribute), "Update")]
    [InlineData(typeof(HttpDeleteAttribute), "Delete")]
    public void Actions_NameStartsWithThePrefixForItsVerb(Type verb, string prefixes)
    {
        var allowed = prefixes.Split(',');
        AssertNone(
            Actions.Where(x => x.GetCustomAttributes(verb).Any() && !allowed.Any(p => x.Name.StartsWith(p, StringComparison.Ordinal))).Select(Name),
            $"{verb.Name} actions must start with {prefixes}");
    }

    [Fact]
    public void Actions_NamesMatchADefaultApiResponsesConvention()
        => DefaultApiResponses.CheckControllerActions(typeof(Startup).Assembly);

    [Fact]
    public void Actions_ReturnShapeMatchesTheName()
    {
        var errors = new List<string>();
        foreach (var action in Actions)
        {
            var returnType = action.ReturnType;
            if (!returnType.IsGenericType || returnType.GetGenericTypeDefinition() != typeof(Task<>))
            {
                errors.Add($"{Name(action)} must return Task<ActionResult> or Task<ActionResult<T>>");
                continue;
            }

            var result = returnType.GetGenericArguments()[0];
            var noReturn = action.Name.StartsWith("CreateNoReturn", StringComparison.Ordinal) || action.Name.StartsWith("UpdateNoReturn", StringComparison.Ordinal);
            if (noReturn && result != typeof(ActionResult))
                errors.Add($"{Name(action)} is NoReturn and must return Task<ActionResult>");

            if (result == typeof(ActionResult)
                && !noReturn
                && !action.Name.StartsWith("Delete", StringComparison.Ordinal)
                && !action.Name.StartsWith("GetFile", StringComparison.Ordinal))
                errors.Add($"{Name(action)} returns no value; name it CreateNoReturn*/UpdateNoReturn*/Delete*/GetFile*");

            if (result.IsGenericType && result.GetGenericTypeDefinition() == typeof(ActionResult<>))
            {
                var value = result.GetGenericArguments()[0];
                if (value.IsGenericType && (value.GetGenericTypeDefinition() == typeof(ListItemsModel<>) || value.GetGenericTypeDefinition() == typeof(PaginatedResponseModel<>)))
                    value = value.GetGenericArguments()[0];
                if (!value.IsValueType && !typeof(IModel).IsAssignableFrom(value))
                    errors.Add($"{Name(action)} returns {value.Name}, which does not implement IModel");
            }
        }
        AssertNone(errors, "Action return shapes");
    }

    [Fact]
    public void Controllers_RouteConstantsAreLowercase()
        => AssertNone(
            Controllers.SelectMany(t => t.GetFields(BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.DeclaredOnly))
                .Where(f => f.IsLiteral && f.FieldType == typeof(string))
                .Select(f => (f, value: (string)f.GetRawConstantValue()!))
                .Where(x => x.value != x.value.ToLowerInvariant())
                .Select(x => $"{x.f.DeclaringType!.Name}.{x.f.Name} = '{x.value}'"),
            "Route constants must be lowercase");

    [Fact]
    public void Actions_EveryActionHasHasPermissionSkipValidate()
        => AssertNone(
            Actions.Where(x => x.GetCustomAttribute<HasPermissionSkipValidateAttribute>() is null).Select(Name),
            $"Actions missing [{nameof(HasPermissionSkipValidateAttribute)}] (standard section 15: the API is open on purpose, so say so on every action)");

    [Fact]
    public void Controllers_NothingRequiresAuthenticationOrCarriesAllowAnonymous()
        => AssertNone(
            Controllers.SelectMany(t => t.GetCustomAttributes(inherit: true).Select(a => (Owner: t.Name, Attribute: a)))
                .Concat(Actions.SelectMany(m => m.GetCustomAttributes(inherit: true).Select(a => (Owner: Name(m), Attribute: a))))
                .Where(x => x.Attribute is Microsoft.AspNetCore.Authorization.IAuthorizeData or Microsoft.AspNetCore.Authorization.IAllowAnonymous)
                .Select(x => $"{x.Owner}: {x.Attribute.GetType().Name}"),
            "The API has no authentication, so neither [Authorize] nor [AllowAnonymous] belongs anywhere");

    [Fact]
    public void Controllers_OnlyInjectTheLoggerFactoryAndMediator()
        => AssertNone(
            Controllers.SelectMany(t => t.GetConstructors())
                .SelectMany(c => c.GetParameters().Select(p => (c, p)))
                .Where(x => x.p.ParameterType != typeof(Microsoft.Extensions.Logging.ILoggerFactory) && x.p.ParameterType != typeof(MediatR.IMediator))
                .Select(x => $"{x.c.DeclaringType!.Name}({x.p.ParameterType.Name} {x.p.Name})"),
            "Controllers go through MediatR only");

    [Fact]
    public void Actions_ReadOnlyModelsAreNeverInput()
        => AssertNone(
            Actions.SelectMany(m => m.GetParameters().Select(p => (m, p)))
                .Where(x => x.p.ParameterType.GetCustomAttribute<ReadOnlyAttribute>() is { IsReadOnly: true })
                .Select(x => $"{Name(x.m)}({x.p.ParameterType.Name})"),
            "[ReadOnly] models are output-only");
}
