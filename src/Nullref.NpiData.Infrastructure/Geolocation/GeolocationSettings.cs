namespace Nullref.NpiData.Infrastructure.Geolocation;

/// <summary>Bound from the <c>Geolocation</c> configuration section.</summary>
public class GeolocationSettings
{
    /// <summary>Base URL of the Nullref Geolocation API gateway. Empty means "not configured": every lookup reports the gateway as unavailable.</summary>
    public string BaseUrl { get; set; } = "";

    /// <summary>Per-request timeout in seconds.</summary>
    public int TimeoutSeconds { get; set; } = 15;

    /// <summary>Lookups in flight at once. The client has no batch call, so this bounds the fan-out.</summary>
    public int MaxConcurrency { get; set; } = 8;

    /// <summary>Attempts per ZIP for transient failures (5xx, timeouts) before the ZIP is reported as failed.</summary>
    public int MaxAttempts { get; set; } = 3;
}
