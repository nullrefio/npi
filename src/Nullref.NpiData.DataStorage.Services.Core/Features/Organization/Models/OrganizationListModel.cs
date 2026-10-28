using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using Nullref.Common.ModelBases.Attributes;

namespace Nullref.NpiData.DataStorage.Services.Core.Features.Organization.Models;

/// <summary>One row of the billing-organization leaderboard: an organization and how many clinicians bill Medicare through it. Not a count of employees.</summary>
[ReadOnly(true)]
public class OrganizationListModel : AbstractValidatableModel, IModel
{
    [Required]
    [Sortable(AppendLast = true)]
    [MaxLength(DbEntity.Provider.MaxLengthValues.Npi)]
    public string Npi { get; internal set; } = string.Empty;

    [Required]
    [Sortable]
    [MaxLength(DbEntity.Provider.MaxLengthValues.OrganizationName)]
    public string Name { get; internal set; } = string.Empty;

    [Sortable]
    [MaxLength(DbEntity.Provider.MaxLengthValues.PracticeCity)]
    public string? City { get; internal set; }

    [Sortable]
    [MaxLength(DbEntity.Provider.MaxLengthValues.PracticeState)]
    public string? State { get; internal set; }

    /// <summary>Clinicians who bill Medicare through the organization, within the taxonomy and state of the query when given.</summary>
    [Required]
    [Sortable(IsDefault = true, IsDefaultAsc = false)]
    public int ClinicianCount { get; internal set; }
}
