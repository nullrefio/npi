using Microsoft.AspNetCore.Http;
using NodaTime;
using Nullref.Common.ModelBases.Attributes;
using Nullref.NpiData.Infrastructure;

namespace Nullref.NpiData.RestApi.ValidatorTests;

/// <summary>
/// API model conventions (standards §9, §18): every model is an <see cref="IModel"/>, never
/// references the data layer, and carries the validation attributes the wire contract relies on.
/// </summary>
public class ModelValidationTests : ValidationBase
{
    private const string EntityNamespace = "Nullref.NpiData.DataStorage";

    private static IEnumerable<PropertyInfo> ModelProperties => Models
        .SelectMany(t => t.GetProperties(BindingFlags.Instance | BindingFlags.Public | BindingFlags.DeclaredOnly))
        .Where(p => p.GetIndexParameters().Length == 0);

    [Fact]
    public void Models_NeverReferenceTheDataLayer()
    {
        var errors = new List<string>();
        var seen = new HashSet<Type>();
        foreach (var model in Models)
            Walk(model, model.Name, errors, seen);
        AssertNone(errors, "API models cannot reference Entity Framework types");

        static void Walk(Type type, string path, List<string> errors, HashSet<Type> seen)
        {
            foreach (var property in type.GetProperties(BindingFlags.Instance | BindingFlags.Public))
            {
                foreach (var t in Unwrap(property.PropertyType))
                {
                    if (t.Namespace?.StartsWith(EntityNamespace, StringComparison.Ordinal) == true
                        && !t.Namespace.StartsWith(EntityNamespace + ".Services", StringComparison.Ordinal))
                        errors.Add($"{path}.{property.Name}: {t.FullName}");
                    else if (!t.IsValueType && t != typeof(string) && seen.Add(t))
                        Walk(t, $"{path}.{property.Name}", errors, seen);
                }
            }
        }

        static IEnumerable<Type> Unwrap(Type t)
        {
            t = Nullable.GetUnderlyingType(t) ?? t;
            if (t.IsArray) return Unwrap(t.GetElementType()!);
            if (t.IsGenericType) return t.GetGenericArguments().SelectMany(Unwrap).Append(t.GetGenericTypeDefinition());
            return [t];
        }
    }

    [Fact]
    public void Models_QueryModelsAreIModel()
        => AssertNone(
            AllTypes.Where(t => !t.IsAbstract && t.Name.EndsWith("QueryModel", StringComparison.Ordinal) && !typeof(IModel).IsAssignableFrom(t)).Select(t => t.FullName!),
            "Types named *QueryModel must implement IModel");

    [Fact]
    public void Models_ContainOnlyModels()
        => AssertNone(
            ModelProperties
                .Where(p => !p.PropertyType.IsValueType && p.PropertyType != typeof(string) && p.PropertyType != typeof(byte[]))
                .Where(p => !typeof(System.Collections.IEnumerable).IsAssignableFrom(p.PropertyType))
                .Where(p => !typeof(Stream).IsAssignableFrom(p.PropertyType) && p.PropertyType != typeof(IFormFile))
                .Where(p => !typeof(IModel).IsAssignableFrom(p.PropertyType))
                .Select(p => $"{Name(p)}: {p.PropertyType.Name}"),
            "Reference-type model properties must implement IModel");

    [Fact]
    public void Models_EveryStringHasMaxLength()
        => AssertNone(
            ModelProperties
                .Where(p => p.PropertyType == typeof(string))
                .Where(p => p.GetCustomAttribute<MaxLengthAttribute>() is null && p.GetCustomAttribute<StringLengthAttribute>() is null)
                .Select(Name),
            "Model string properties need [MaxLength] (reuse the entity's MaxLengthValues constant)");

    [Fact]
    public void Models_EnumPropertiesHaveEnumDataType()
        => AssertNone(
            ModelProperties
                .Where(p => (Nullable.GetUnderlyingType(p.PropertyType) ?? p.PropertyType).IsEnum)
                .Where(p => p.GetCustomAttribute<EnumDataTypeAttribute>() is null)
                .Select(Name),
            "Enum model properties need [EnumDataType]");

    [Fact]
    public void Models_NodaTimePropertiesHaveRangeAttributes()
    {
        var properties = ModelProperties.ToList();
        AssertNone(
            properties
                .Where(p => (Nullable.GetUnderlyingType(p.PropertyType) ?? p.PropertyType) == typeof(LocalDate))
                .Where(p => p.GetCustomAttribute<LocalDateRangeAttribute>() is null)
                .Select(Name),
            "LocalDate model properties need [LocalDateRange]");
        AssertNone(
            properties
                .Where(p => (Nullable.GetUnderlyingType(p.PropertyType) ?? p.PropertyType) == typeof(LocalDateTime))
                .Where(p => p.GetCustomAttribute<LocalDateTimeRangeAttribute>() is null)
                .Select(Name),
            "LocalDateTime model properties need [LocalDateTimeRange]");
    }

    [Fact]
    public void Models_NeverUseDateTime()
        => AssertNone(
            ModelProperties
                .Where(p => (Nullable.GetUnderlyingType(p.PropertyType) ?? p.PropertyType) == typeof(DateTime))
                .Select(Name),
            "API models use NodaTime LocalDate/LocalDateTime, never DateTime");

    [Fact]
    public void Models_NonNullableValueTypesAreRequired()
        => AssertNone(
            ModelProperties
                .Where(p => p.PropertyType.IsValueType && Nullable.GetUnderlyingType(p.PropertyType) is null)
                .Where(p => p.GetCustomAttribute<RequiredAttribute>() is null)
                .Where(p => p.CanWrite)
                .Select(Name),
            "Non-nullable value-type model properties need [Required]");

    [Fact]
    public void Models_ReadOnlyTypesHaveNoPublicSetters()
        => AssertNone(
            Models.Where(t => t.GetCustomAttribute<ReadOnlyAttribute>() is { IsReadOnly: true })
                .SelectMany(t => t.GetProperties(BindingFlags.Instance | BindingFlags.Public | BindingFlags.DeclaredOnly))
                .Where(p => p.GetSetMethod() is not null)
                .Select(Name),
            "[ReadOnly(true)] models expose { get; internal set; } only");

    [Fact]
    public void Models_AutoTrimOnlyOnValidatableTypes()
        => AssertNone(
            AllTypes.Where(t => !typeof(IValidatableObject).IsAssignableFrom(t))
                .SelectMany(t => t.GetProperties(BindingFlags.Instance | BindingFlags.Public | BindingFlags.DeclaredOnly))
                .Where(p => p.GetCustomAttribute<AutoTrimAttribute>() is not null)
                .Select(Name),
            "[AutoTrim] only runs on IValidatableObject types");

    [Fact]
    public void Enums_HaveUniqueNames()
        => AssertNone(
            AllTypes.Where(t => t.IsEnum).GroupBy(t => t.Name).Where(g => g.Count() > 1).SelectMany(g => g.Select(t => t.FullName!)),
            "Enum type names must be unique across the platform");
}
