using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using Nullref.Common.ModelBases.Attributes;

namespace Nullref.NpiData.DataStorage.Services.Core.Features.Provider.Models;

/// <summary>A practice location of a Medicare enrollment (PPEF): city, state and ZIP only. CMS publishes no street address in this file.</summary>
[ReadOnly(true)]
public class MedicareEnrollmentLocationModel : AbstractValidatableModel, IModel
{
    [MaxLength(DbEntity.MedicareEnrollmentLocation.MaxLengthValues.City)]
    public string? City { get; internal set; }

    [MaxLength(DbEntity.MedicareEnrollmentLocation.MaxLengthValues.State)]
    public string? State { get; internal set; }

    [MaxLength(DbEntity.MedicareEnrollmentLocation.MaxLengthValues.Zip5)]
    public string? Zip5 { get; internal set; }
}
