using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using Nullref.Common.ModelBases.Attributes;

namespace Nullref.NpiData.DataStorage.Services.Core.Features.Provider.Models;

/// <summary>
/// A secondary practice location NPPES lists for the provider (the main practice address is on the provider itself). As NPPES writes it, in file order.
/// The street lines are withheld, like the main address, when the provider has a documented address suppression.
/// </summary>
[ReadOnly(true)]
public class ProviderLocationModel : AbstractValidatableModel, IModel
{
    [MaxLength(DbEntity.ProviderPracticeLocation.MaxLengthValues.AddressLine)]
    public string? AddressLine1 { get; internal set; }

    [MaxLength(DbEntity.ProviderPracticeLocation.MaxLengthValues.AddressLine)]
    public string? AddressLine2 { get; internal set; }

    [MaxLength(DbEntity.ProviderPracticeLocation.MaxLengthValues.City)]
    public string? City { get; internal set; }

    /// <summary>A 2-letter code for US addresses, free text for foreign ones.</summary>
    [MaxLength(DbEntity.ProviderPracticeLocation.MaxLengthValues.State)]
    public string? State { get; internal set; }

    [MaxLength(DbEntity.ProviderPracticeLocation.MaxLengthValues.PostalCode)]
    public string? PostalCode { get; internal set; }

    [MaxLength(DbEntity.ProviderPracticeLocation.MaxLengthValues.CountryCode)]
    public string? CountryCode { get; internal set; }

    /// <summary>Digits only.</summary>
    [MaxLength(DbEntity.ProviderPracticeLocation.MaxLengthValues.Phone)]
    public string? Phone { get; internal set; }

    [MaxLength(DbEntity.ProviderPracticeLocation.MaxLengthValues.PhoneExtension)]
    public string? PhoneExtension { get; internal set; }
}
