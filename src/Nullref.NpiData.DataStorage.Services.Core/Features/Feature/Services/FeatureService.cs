using Nullref.Analyzers.CommandQueryGenerator;
using Nullref.NpiData.DataStorage.Services.Core.Features.Feature.Models;
using Nullref.NpiData.Infrastructure;

namespace Nullref.NpiData.DataStorage.Services.Core.Features.Feature.Services;

public interface IFeatureService
{
    /// <summary>The release switches (<c>Features</c> section), all off unless configured, and the start of the change history.</summary>
    [QueryMethod]
    Task<FeatureFlagsModel> Get();
}

/// <summary>Reports the <see cref="FeatureSettings"/> read at startup, and the date of the oldest change in the change feed (one aggregate query).</summary>
[ScopedLifetime]
public class FeatureService : ServiceBase, IFeatureService
{
    private readonly FeatureSettings _settings;

    public FeatureService(IServiceConfiguration serviceConfiguration, FeatureSettings settings)
        : base(serviceConfiguration)
    {
        _settings = settings.ThrowIfArgumentNull();
    }

    public async Task<FeatureFlagsModel> Get()
    {
        var oldest = await _context.ProviderChange.AsNoTracking().MinAsync(x => (DateTime?)x.DetectedTimestamp);
        return new FeatureFlagsModel
        {
            BulkVerify = _settings.BulkVerify,
            ExclusionBanner = _settings.ExclusionBanner,
            RecruiterSignals = _settings.RecruiterSignals,
            ChangeHistoryStart = oldest?.ToLocalDate(),
        };
    }
}
