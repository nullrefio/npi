using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using NodaTime;
using Nullref.Common.ModelBases.Attributes;

namespace Nullref.NpiData.DataStorage.Services.Core.Features.Provider.Models;

/// <summary>An additional name NPPES lists for an organization: a doing-business-as name, a former legal business name or another name. As NPPES writes it.</summary>
[ReadOnly(true)]
public class ProviderOtherNameModel : AbstractValidatableModel, IModel
{
    [Required]
    [MaxLength(DbEntity.ProviderOtherName.MaxLengthValues.Name)]
    public string Name { get; internal set; } = string.Empty;

    [Required]
    [EnumDataType(typeof(ProviderOtherNameTypeConstants))]
    public ProviderOtherNameTypeConstants NameType { get; internal set; }

    /// <summary>The day NPPES created the entry.</summary>
    [LocalDateRange]
    public LocalDate? CreatedDate { get; internal set; }
}
