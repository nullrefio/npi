using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using Nullref.Common.ModelBases.Attributes;

namespace Nullref.NpiData.DataStorage.Services.Core.Features.MapPoint.Models;

/// <summary>The marker layers of the shortage map (plan W8). The names are the values of the <c>layer</c> query parameter.</summary>
public static class MapPointLayers
{
    public const string Hrsa340B = "Hrsa340B";
    public const string VaFacilities = "VaFacilities";

    /// <summary>The ownership explorer's layer (plan executive phase 1, G5); it has its own query, <c>map-point/ownership</c>.</summary>
    public const string Ownership = "Ownership";

    public static readonly IReadOnlyList<string> All = [Hrsa340B, VaFacilities];
}

/// <summary>One facility as a marker on the map. A 340B entity is placed at the centre of its ZIP code (the export has no coordinates); a VA facility at VA's own coordinates.</summary>
[ReadOnly(true)]
public class MapPointModel : AbstractValidatableModel, IModel
{
    /// <summary>The 340B ID or the VA facility id.</summary>
    [Required]
    [MaxLength(DbEntity.VaFacility.MaxLengthValues.VaFacilityId)]
    public string Id { get; internal set; } = string.Empty;

    [Required]
    [MaxLength(DbEntity.Facility340BEntity.MaxLengthValues.Name)]
    public string Name { get; internal set; } = string.Empty;

    /// <summary>The 340B entity type or the VA classification.</summary>
    [MaxLength(DbEntity.Facility340BEntity.MaxLengthValues.EntityType)]
    public string? Detail { get; internal set; }

    [MaxLength(DbEntity.Facility340BEntity.MaxLengthValues.City)]
    public string? City { get; internal set; }

    [MaxLength(DbEntity.Facility340BEntity.MaxLengthValues.State)]
    public string? State { get; internal set; }

    [Required]
    public double Latitude { get; internal set; }

    [Required]
    public double Longitude { get; internal set; }

    /// <summary>The CCN of a 340B entity that lists one: the facility page is <c>/facility/{ccn}</c> when that facility is in the lookup.</summary>
    [MaxLength(DbEntity.Facility340BEntity.MaxLengthValues.Ccn)]
    public string? Ccn { get; internal set; }
}
