using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using Nullref.Common.ModelBases.Attributes;

namespace Nullref.NpiData.DataStorage.Services.Core.Features.Provider.Models;

/// <summary>One group practice a clinician is affiliated with, at one address, as CMS lists it.</summary>
[ReadOnly(true)]
public class ProviderGroupModel : AbstractValidatableModel, IModel
{
    /// <summary>The group's Medicare PECOS associate ID; the key for "others in this group".</summary>
    [MaxLength(DbEntity.ProviderGroupAffiliation.MaxLengthValues.GroupPacId)]
    public string? GroupPacId { get; internal set; }

    [MaxLength(DbEntity.ProviderGroupAffiliation.MaxLengthValues.GroupName)]
    public string? GroupName { get; internal set; }

    public int? GroupMemberCount { get; internal set; }

    [MaxLength(DbEntity.ProviderGroupAffiliation.MaxLengthValues.AddressLine1)]
    public string? AddressLine1 { get; internal set; }

    [MaxLength(DbEntity.ProviderGroupAffiliation.MaxLengthValues.AddressLine2)]
    public string? AddressLine2 { get; internal set; }

    [MaxLength(DbEntity.ProviderGroupAffiliation.MaxLengthValues.City)]
    public string? City { get; internal set; }

    [MaxLength(DbEntity.ProviderGroupAffiliation.MaxLengthValues.State)]
    public string? State { get; internal set; }

    [MaxLength(DbEntity.ProviderGroupAffiliation.MaxLengthValues.PostalCode)]
    public string? PostalCode { get; internal set; }

    [MaxLength(DbEntity.ProviderGroupAffiliation.MaxLengthValues.Phone)]
    public string? Phone { get; internal set; }

    [Required]
    [EnumDataType(typeof(MedicareAssignmentConstants))]
    public MedicareAssignmentConstants AcceptsMedicareAssignment { get; internal set; }
}
