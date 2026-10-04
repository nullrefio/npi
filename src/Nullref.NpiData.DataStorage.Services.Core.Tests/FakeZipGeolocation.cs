using Nullref.NpiData.Infrastructure.Geolocation;

namespace Nullref.NpiData.DataStorage.Services.Core.Tests;

/// <summary>A gateway that answers from a dictionary and records what it was asked. A ZIP it has no entry for is "not found".</summary>
public sealed class FakeZipGeolocation : IZipGeolocationService
{
    public Dictionary<string, ZipLocation> Answers { get; } = new();

    public List<string> Calls { get; } = [];

    /// <summary>When true every lookup reports the gateway as unavailable.</summary>
    public bool Down { get; set; }

    public Task<IReadOnlyList<ZipLocation>> Resolve(IReadOnlyCollection<string> zip5s, CancellationToken cancellationToken = default)
    {
        Calls.AddRange(zip5s);
        IReadOnlyList<ZipLocation> result = zip5s.Select(z => Down
            ? new ZipLocation(z, ZipLookupOutcome.Unavailable, Error: "down")
            : Answers.TryGetValue(z, out var a) ? a : new ZipLocation(z, ZipLookupOutcome.NotFound)).ToList();
        return Task.FromResult(result);
    }
}
