using Nullref.Analyzers.CommandQueryGenerator;
using Nullref.NpiData.DataStorage.Services.Core.Features.Feature.Models;
using Nullref.NpiData.Infrastructure;

namespace Nullref.NpiData.DataStorage.Services.Core.Features.Feature.Services;

public interface IFeatureService
{
    /// <summary>The release switches (<c>Features</c> section). Both are off unless configured.</summary>
    [QueryMethod]
    Task<FeatureFlagsModel> Get();
}

/// <summary>Reports the <see cref="FeatureSettings"/> read at startup. No database access.</summary>
[ScopedLifetime]
public class FeatureService : ServiceBase, IFeatureService
{
    private readonly FeatureSettings _settings;

    public FeatureService(IServiceConfiguration serviceConfiguration, FeatureSettings settings)
        : base(serviceConfiguration)
    {
        _settings = settings.ThrowIfArgumentNull();
    }

    public Task<FeatureFlagsModel> Get()
        => Task.FromResult(new FeatureFlagsModel { BulkVerify = _settings.BulkVerify, ExclusionBanner = _settings.ExclusionBanner });
}
