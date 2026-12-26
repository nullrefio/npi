using Nullref.NpiData.DataStorage.Services.Core.Features.ProviderChange.Models;

namespace Nullref.NpiData.DataStorage.Services.Core.Features.ProviderChange.Utilities;

public static class Extensions
{
    public static ProviderChangeModel ToModel(this DbEntity.ProviderChange item) => new()
    {
        Sequence = item.Sequence,
        Npi = item.Npi,
        ChangeType = item.ChangeType,
        DetectedTimestamp = item.DetectedTimestamp.ToLocalDateTime(),
        Summary = item.Summary,
        OldValue = item.OldValue,
        NewValue = item.NewValue,
    };
}
