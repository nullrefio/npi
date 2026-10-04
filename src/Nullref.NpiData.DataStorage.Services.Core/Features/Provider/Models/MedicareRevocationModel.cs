using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using NodaTime;
using Nullref.Common.ModelBases.Attributes;

namespace Nullref.NpiData.DataStorage.Services.Core.Features.Provider.Models;

/// <summary>A Medicare revocation as the CMS file states it. Every field is null when the file does not give it.</summary>
[ReadOnly(true)]
public class MedicareRevocationModel : AbstractValidatableModel, IModel
{
    [LocalDateRange]
    public LocalDate? RevocationDate { get; internal set; }

    [MaxLength(DbEntity.ProviderRevocation.MaxLengthValues.ReasonCode)]
    public string? ReasonCode { get; internal set; }

    [MaxLength(DbEntity.ProviderRevocation.MaxLengthValues.ReasonDescription)]
    public string? ReasonDescription { get; internal set; }

    [LocalDateRange]
    public LocalDate? ReenrollmentBarEndDate { get; internal set; }
}
