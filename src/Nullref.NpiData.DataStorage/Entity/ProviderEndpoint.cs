namespace Nullref.NpiData.DataStorage.Entity;

/// <summary>
/// An electronic endpoint NPPES lists for a provider (the NPPES "Endpoint Reference File", plan X1): a Direct messaging address, an HIE or FHIR
/// URL, a website. As published: the address is whatever the provider typed. The affiliated organization's name is kept, <b>its address columns are not
/// read</b>. Written only by the <c>NppesEndpoint</c> importer.
/// </summary>
public class ProviderEndpoint : AuditableEntityBase
{
    public readonly struct MaxLengthValues
    {
        public const int EndpointType = 20;
        public const int EndpointTypeDescription = 100;
        public const int Endpoint = 1000;
        public const int Description = 1000;
        public const int UseCode = 30;
        public const int UseDescription = 100;
        public const int AffiliationName = 100;
    }

    [PrimaryKeyExtended(clustered: false)]
    public Guid Id { get; internal set; } = Guid.NewGuid();

    [Required]
    [Indexed]
    public Guid ProviderId { get; set; }

    /// <summary>NPPES endpoint type: DIRECT, CONNECT, SOAP, FHIR, REST or OTHERS.</summary>
    [Required]
    [MaxLength(MaxLengthValues.EndpointType)]
    [Indexed]
    public string EndpointType { get; set; } = string.Empty;

    [MaxLength(MaxLengthValues.EndpointTypeDescription)]
    public string? EndpointTypeDescription { get; set; }

    /// <summary>The address or URL as published.</summary>
    [Required]
    [MaxLength(MaxLengthValues.Endpoint)]
    public string Endpoint { get; set; } = string.Empty;

    [MaxLength(MaxLengthValues.Description)]
    public string? Description { get; set; }

    [MaxLength(MaxLengthValues.UseCode)]
    public string? UseCode { get; set; }

    [MaxLength(MaxLengthValues.UseDescription)]
    public string? UseDescription { get; set; }

    /// <summary>Whether the endpoint belongs to an affiliated organization (NPPES Y/N); null when blank.</summary>
    public bool? IsAffiliated { get; set; }

    /// <summary>The affiliated organization's legal business name; its address is never imported.</summary>
    [MaxLength(MaxLengthValues.AffiliationName)]
    public string? AffiliationName { get; set; }

    // Navigation properties
    public virtual Provider Provider { get; set; }
}
