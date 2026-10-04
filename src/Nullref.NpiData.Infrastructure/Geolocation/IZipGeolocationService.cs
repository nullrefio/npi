namespace Nullref.NpiData.Infrastructure.Geolocation;

/// <summary>How one ZIP lookup ended.</summary>
public enum ZipLookupOutcome
{
    /// <summary>The gateway returned a coordinate.</summary>
    Resolved = 1,

    /// <summary>The gateway answered 404/422: it has no such ZIP. Not retried until the cache entry is old.</summary>
    NotFound = 2,

    /// <summary>The gateway could not answer (down, timeout, 5xx). Nothing is cached; the caller may retry later.</summary>
    Unavailable = 3,
}

/// <summary>Result for one ZIP. <see cref="Latitude"/>/<see cref="Longitude"/>/<see cref="StateCode"/> are set only when <see cref="Outcome"/> is <see cref="ZipLookupOutcome.Resolved"/>.</summary>
public record ZipLocation(string Zip5, ZipLookupOutcome Outcome, double? Latitude = null, double? Longitude = null, string? StateCode = null, string? Error = null);

/// <summary>
/// The only class that knows the Nullref Geolocation client. The client exposes no county FIPS and no batch call, so the
/// service fans out one call per ZIP and county comes from the Census ZCTA file instead.
/// </summary>
public interface IZipGeolocationService
{
    /// <summary>Resolves each distinct ZIP5. Never throws for a per-ZIP failure; returns one entry per distinct input, in input order.</summary>
    Task<IReadOnlyList<ZipLocation>> Resolve(IReadOnlyCollection<string> zip5s, CancellationToken cancellationToken = default);
}
