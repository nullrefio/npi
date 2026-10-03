using System.Net.Http;
using Microsoft.Extensions.DependencyInjection;

namespace Nullref.NpiData.ApiClient
{
    /// <summary>One entry point with a client per API area. The base URL is the host only, e.g. https://npi.example.com.</summary>
    public sealed class NpiDataClient
    {
        public NpiDataClient(string baseUrl, HttpClient httpClient = null)
        {
            var url = (baseUrl ?? throw new ArgumentNullException(nameof(baseUrl))).TrimEnd('/');
            var http = httpClient ?? new HttpClient();
            Provider = new ProviderClient(url, http);
            Taxonomy = new TaxonomyClient(url, http);
            ImportRun = new ImportRunClient(url, http);
            Facility = new FacilityClient(url, http);
        }

        public IProviderClient Provider { get; }
        public ITaxonomyClient Taxonomy { get; }
        public IImportRunClient ImportRun { get; }
        public IFacilityClient Facility { get; }
    }

    public sealed class NpiDataClientOptions
    {
        public string BaseUrl { get; set; }
    }

    public static class NpiDataClientServiceCollectionExtensions
    {
        /// <summary>Registers <see cref="NpiDataClient"/> (singleton) on a factory-managed HttpClient.</summary>
        public static IServiceCollection AddNpiDataClient(this IServiceCollection services, Action<NpiDataClientOptions> configure)
        {
            var options = new NpiDataClientOptions();
            configure(options);
            if (string.IsNullOrWhiteSpace(options.BaseUrl)) throw new ArgumentException("BaseUrl is required.", nameof(configure));
            services.AddHttpClient(nameof(NpiDataClient));
            services.AddSingleton(sp => new NpiDataClient(options.BaseUrl, sp.GetRequiredService<IHttpClientFactory>().CreateClient(nameof(NpiDataClient))));
            return services;
        }
    }
}
