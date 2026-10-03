using System.ComponentModel;
using System.ComponentModel.DataAnnotations;

namespace Nullref.NpiData.DataStorage.Services.Core.Features.Facility.Models;

/// <summary>One facility with the number of clinicians CMS lists as affiliated with it.</summary>
[ReadOnly(true)]
public class FacilityModel : FacilityListModel
{
    /// <summary>How many providers are affiliated with this CCN (<c>GET api/v1/provider?facilityCcnFilter=...</c> lists them).</summary>
    [Required]
    public int AffiliatedProviderCount { get; internal set; }
}
