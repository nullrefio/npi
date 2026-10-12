using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using Nullref.Common.ModelBases.Attributes;

namespace Nullref.NpiData.DataStorage.Services.Core.Features.Provider.Models;

/// <summary>
/// An electronic endpoint NPPES lists for the provider: a Direct messaging address, an HIE or FHIR URL, a website. The address is whatever the provider
/// or its organization typed, shown as published and never checked. The affiliated organization's own address is not carried.
/// </summary>
[ReadOnly(true)]
public class ProviderEndpointModel : AbstractValidatableModel, IModel
{
    /// <summary>DIRECT, CONNECT, SOAP, FHIR, REST or OTHERS.</summary>
    [Required]
    [MaxLength(DbEntity.ProviderEndpoint.MaxLengthValues.EndpointType)]
    public string EndpointType { get; internal set; } = string.Empty;

    [MaxLength(DbEntity.ProviderEndpoint.MaxLengthValues.EndpointTypeDescription)]
    public string? EndpointTypeDescription { get; internal set; }

    [Required]
    [MaxLength(DbEntity.ProviderEndpoint.MaxLengthValues.Endpoint)]
    public string Endpoint { get; internal set; } = string.Empty;

    [MaxLength(DbEntity.ProviderEndpoint.MaxLengthValues.Description)]
    public string? Description { get; internal set; }

    [MaxLength(DbEntity.ProviderEndpoint.MaxLengthValues.UseCode)]
    public string? UseCode { get; internal set; }

    [MaxLength(DbEntity.ProviderEndpoint.MaxLengthValues.UseDescription)]
    public string? UseDescription { get; internal set; }

    /// <summary>True when NPPES says the endpoint belongs to an affiliated organization; null when it does not say.</summary>
    public bool? IsAffiliated { get; internal set; }

    /// <summary>The affiliated organization's legal business name.</summary>
    [MaxLength(DbEntity.ProviderEndpoint.MaxLengthValues.AffiliationName)]
    public string? AffiliationName { get; internal set; }
}
