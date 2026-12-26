using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using Nullref.Common.ModelBases.Attributes;

namespace Nullref.NpiData.DataStorage.Services.Core.Features.Provider.Models;

/// <summary>
/// An organization a clinician bills Medicare through, from the CMS PPEF reassignments (computed into <c>provider_billing_organization</c>). <b>Billing is not
/// employment</b>: it says where the clinician sends Medicare payments, not who employs them. Clinicians who do not bill Medicare are not in the file.
/// </summary>
[ReadOnly(true)]
public class MedicareBillsThroughModel : AbstractValidatableModel, IModel
{
    /// <summary>The organization's NPI; the organization page is <c>/organization/{OrganizationNpi}</c>.</summary>
    [Required]
    [MaxLength(DbEntity.Provider.MaxLengthValues.Npi)]
    public string OrganizationNpi { get; internal set; }

    /// <summary>The organization's legal business name from NPPES; null when NPPES has none.</summary>
    [MaxLength(DbEntity.Provider.MaxLengthValues.OrganizationName)]
    public string? OrganizationName { get; internal set; }

    /// <summary>The state of the organization's Medicare enrollment, when CMS published one.</summary>
    [MaxLength(DbEntity.ProviderBillingOrganization.MaxLengthValues.EnrollmentState)]
    public string? EnrollmentState { get; internal set; }
}
