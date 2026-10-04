namespace Nullref.NpiData.Infrastructure.Geolocation;

/// <summary>
/// The geolocation gateway could not answer (down, timeout, not configured), so a distance search cannot be run. The API answers 503 with the
/// message. Deliberately not a <see cref="SystemException"/>, which the exception middleware would turn into a 500.
/// </summary>
public sealed class GeolocationUnavailableException(string message) : Exception(message);
