using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using Nullref.Common.ModelBases.Attributes;

namespace Nullref.NpiData.DataStorage.Services.Core.Features.Provider.Models;

/// <summary>
/// What CMS's Medicare utilisation files say a provider did, per file and with each file's own data year. The whole model is <c>null</c> on
/// <see cref="ProviderModel.PracticeActivity"/> when none of the three files has the NPI. Medicare fee-for-service only: it says nothing about
/// a provider's other patients, and it is not a measure of quality.
/// </summary>
[ReadOnly(true)]
public class PracticeActivityModel : AbstractValidatableModel, IModel
{
    public PracticeMedicareModel? Medicare { get; internal set; }

    /// <summary>The data year of <see cref="TopServices"/>; null when the list is empty.</summary>
    public int? TopServicesDataYear { get; internal set; }

    [Required]
    public List<PracticeTopServiceModel> TopServices { get; internal set; } = [];

    public PracticePartDModel? PartD { get; internal set; }
}
