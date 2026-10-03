using Microsoft.AspNetCore.Mvc.ModelBinding;
using NodaTime;
using NodaTime.Text;

namespace Nullref.NpiData.Infrastructure;

/// <summary>
/// Lets <c>[FromQuery]</c>/<c>[FromRoute]</c> bind NodaTime's <see cref="LocalDate"/> and
/// <see cref="LocalDateTime"/> straight from a query string or route value.
/// </summary>
/// <remarks>
/// ASP.NET Core's built-in <c>SimpleTypeModelBinder</c> only knows a type that implements
/// <c>IParsable&lt;T&gt;</c> or has a registered <see cref="System.ComponentModel.TypeConverter"/>,
/// and NodaTime deliberately has neither — it wants callers to pick a pattern instead of parsing
/// with the ambient culture. A JSON request body gets NodaTime support for free from
/// <c>NodaTime.Serialization.SystemTextJson</c> (see <c>Startup.ConfigureServices</c>); this
/// gives query-string and route-value binding the same coverage, over the same ISO-8601 shapes:
/// <c>yyyy-MM-dd</c> for <see cref="LocalDate"/>, extended ISO (<c>yyyy-MM-ddTHH:mm:ss</c>, an
/// optional fractional-second part) for <see cref="LocalDateTime"/>. Registered in
/// <c>Startup.ConfigureServices</c> via <c>AddMvcOptions</c>.
/// </remarks>
public sealed class NodaTimeModelBinderProvider : IModelBinderProvider
{
    public IModelBinder? GetBinder(ModelBinderProviderContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        var modelType = Nullable.GetUnderlyingType(context.Metadata.ModelType) ?? context.Metadata.ModelType;

        if (modelType == typeof(LocalDate))
            return new LocalDateModelBinder();

        if (modelType == typeof(LocalDateTime))
            return new LocalDateTimeModelBinder();

        return null;
    }
}

internal sealed class LocalDateModelBinder : IModelBinder
{
    public Task BindModelAsync(ModelBindingContext bindingContext)
    {
        ArgumentNullException.ThrowIfNull(bindingContext);

        var name = bindingContext.ModelName;
        var result = bindingContext.ValueProvider.GetValue(name);
        if (result == ValueProviderResult.None)
            return Task.CompletedTask;

        bindingContext.ModelState.SetModelValue(name, result);

        var value = result.FirstValue;
        if (string.IsNullOrWhiteSpace(value))
            return Task.CompletedTask;

        var parsed = LocalDatePattern.Iso.Parse(value);
        if (!parsed.Success)
        {
            bindingContext.ModelState.TryAddModelError(name, $"The value '{value}' is not a valid date. Use yyyy-MM-dd.");
            return Task.CompletedTask;
        }

        bindingContext.Result = ModelBindingResult.Success(parsed.Value);
        return Task.CompletedTask;
    }
}

internal sealed class LocalDateTimeModelBinder : IModelBinder
{
    public Task BindModelAsync(ModelBindingContext bindingContext)
    {
        ArgumentNullException.ThrowIfNull(bindingContext);

        var name = bindingContext.ModelName;
        var result = bindingContext.ValueProvider.GetValue(name);
        if (result == ValueProviderResult.None)
            return Task.CompletedTask;

        bindingContext.ModelState.SetModelValue(name, result);

        var value = result.FirstValue;
        if (string.IsNullOrWhiteSpace(value))
            return Task.CompletedTask;

        var parsed = LocalDateTimePattern.ExtendedIso.Parse(value);
        if (!parsed.Success)
        {
            bindingContext.ModelState.TryAddModelError(name, $"The value '{value}' is not a valid date/time. Use ISO-8601.");
            return Task.CompletedTask;
        }

        bindingContext.Result = ModelBindingResult.Success(parsed.Value);
        return Task.CompletedTask;
    }
}
