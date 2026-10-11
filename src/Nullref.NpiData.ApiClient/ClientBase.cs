using System.Net.Http;
using NodaTime.Serialization.SystemTextJson;

namespace Nullref.NpiData.ApiClient
{
    /// <summary>
    /// Base for every generated client. The NPI API is open, so there is no authentication; callers
    /// can still add headers to every request through <see cref="TemplateRequestHeaders"/>.
    /// </summary>
    public abstract class ClientBase : IDisposable
    {
        private bool disposedValue;

        public List<Tuple<string, string>> TemplateRequestHeaders { get; } = new List<Tuple<string, string>>();

        protected virtual void Dispose(bool disposing)
        {
            if (!disposedValue) disposedValue = true;
        }

        void IDisposable.Dispose()
        {
            Dispose(disposing: true);
            GC.SuppressFinalize(this);
        }

        internal static void Prepare(HttpClient client, HttpRequestMessage request, IEnumerable<Tuple<string, string>> headers)
        {
            // Drop any null-keyed default headers; they make HttpClient throw.
            var kept = client.DefaultRequestHeaders.Where(x => x.Key != null).ToList();
            if (kept.Count != client.DefaultRequestHeaders.Count())
            {
                client.DefaultRequestHeaders.Clear();
                foreach (var item in kept) client.DefaultRequestHeaders.Add(item.Key, item.Value);
            }

            foreach (var h in headers) request.Headers.Add(h.Item1, h.Item2);
        }
    }

    public partial class ProviderClient
    {
        static partial void UpdateJsonSerializerSettings(System.Text.Json.JsonSerializerOptions settings) => settings.ConfigureForNodaTime(NodaTime.DateTimeZoneProviders.Tzdb);

        partial void PrepareRequest(HttpClient client, HttpRequestMessage request, string url) => Prepare(client, request, TemplateRequestHeaders);
    }

    public partial class TaxonomyClient
    {
        static partial void UpdateJsonSerializerSettings(System.Text.Json.JsonSerializerOptions settings) => settings.ConfigureForNodaTime(NodaTime.DateTimeZoneProviders.Tzdb);

        partial void PrepareRequest(HttpClient client, HttpRequestMessage request, string url) => Prepare(client, request, TemplateRequestHeaders);
    }

    public partial class ImportRunClient
    {
        static partial void UpdateJsonSerializerSettings(System.Text.Json.JsonSerializerOptions settings) => settings.ConfigureForNodaTime(NodaTime.DateTimeZoneProviders.Tzdb);

        partial void PrepareRequest(HttpClient client, HttpRequestMessage request, string url) => Prepare(client, request, TemplateRequestHeaders);
    }

    public partial class FacilityClient
    {
        static partial void UpdateJsonSerializerSettings(System.Text.Json.JsonSerializerOptions settings) => settings.ConfigureForNodaTime(NodaTime.DateTimeZoneProviders.Tzdb);

        partial void PrepareRequest(HttpClient client, HttpRequestMessage request, string url) => Prepare(client, request, TemplateRequestHeaders);
    }

    public partial class MedicalEquipmentSupplierClient
    {
        static partial void UpdateJsonSerializerSettings(System.Text.Json.JsonSerializerOptions settings) => settings.ConfigureForNodaTime(NodaTime.DateTimeZoneProviders.Tzdb);

        partial void PrepareRequest(HttpClient client, HttpRequestMessage request, string url) => Prepare(client, request, TemplateRequestHeaders);
    }
}
