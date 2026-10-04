using Microsoft.Extensions.Logging;
using Nullref.Geolocation.ApiGateway.ApiClient;

namespace Nullref.NpiData.Infrastructure.Geolocation;

/// <summary><see cref="IZipGeolocationService"/> over <see cref="ILocationClient.ZipAsync(string, CancellationToken)"/>.</summary>
public class ZipGeolocationService : IZipGeolocationService
{
    private readonly ILocationClient? _client;
    private readonly GeolocationSettings _settings;
    private readonly ILogger<ZipGeolocationService> _logger;

    public ZipGeolocationService(ILocationClient? client, GeolocationSettings settings, ILogger<ZipGeolocationService> logger)
    {
        _client = client;
        _settings = settings;
        _logger = logger;
    }

    public async Task<IReadOnlyList<ZipLocation>> Resolve(IReadOnlyCollection<string> zip5s, CancellationToken cancellationToken = default)
    {
        var zips = zip5s.Where(z => !string.IsNullOrWhiteSpace(z)).Select(z => z.Trim()).Distinct(StringComparer.Ordinal).ToList();
        var results = new ZipLocation[zips.Count];
        using var gate = new SemaphoreSlim(Math.Max(1, _settings.MaxConcurrency));

        await Task.WhenAll(zips.Select(async (zip, i) =>
        {
            await gate.WaitAsync(cancellationToken);
            try { results[i] = await ResolveOne(zip, cancellationToken); }
            finally { gate.Release(); }
        }));

        return results;
    }

    private async Task<ZipLocation> ResolveOne(string zip, CancellationToken cancellationToken)
    {
        if (_client is null) return new ZipLocation(zip, ZipLookupOutcome.Unavailable, Error: "Geolocation:BaseUrl is not configured.");
        if (zip.Length != 5 || !zip.All(char.IsAsciiDigit)) return new ZipLocation(zip, ZipLookupOutcome.NotFound, Error: "Not a 5-digit ZIP.");

        var attempts = Math.Max(1, _settings.MaxAttempts);
        string? error = null;
        for (var attempt = 1; attempt <= attempts; attempt++)
        {
            try
            {
                var info = await _client.ZipAsync(zip, cancellationToken);
                if (info is null) return new ZipLocation(zip, ZipLookupOutcome.NotFound, Error: "Empty response.");
                return new ZipLocation(zip, ZipLookupOutcome.Resolved, info.Latitude, info.Longitude, string.IsNullOrWhiteSpace(info.State) ? null : info.State.Trim());
            }
            catch (ApiException e) when (e.StatusCode is 404 or 422 or 400)
            {
                return new ZipLocation(zip, ZipLookupOutcome.NotFound, Error: $"HTTP {e.StatusCode}");
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception e) when (e is ApiException or HttpRequestException or OperationCanceledException)
            {
                error = e is ApiException a ? $"HTTP {a.StatusCode}" : e.GetType().Name;
                _logger.LogWarning("Geolocation lookup of {Zip} failed (attempt {Attempt}/{Attempts}): {Error}", zip, attempt, attempts, error);
                if (attempt < attempts) await Task.Delay(TimeSpan.FromMilliseconds(200 * attempt * attempt), cancellationToken);
            }
        }

        return new ZipLocation(zip, ZipLookupOutcome.Unavailable, Error: error);
    }
}
