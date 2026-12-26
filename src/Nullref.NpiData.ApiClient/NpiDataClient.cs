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
            Area = new AreaClient(url, http);
            Facility = new FacilityClient(url, http);
            Feature = new FeatureClient(url, http);
            FeeSchedule = new FeeScheduleClient(url, http);
            Health = new HealthClient(url, http);
            ImportRun = new ImportRunClient(url, http);
            Landing = new LandingClient(url, http);
            MapPoint = new MapPointClient(url, http);
            Market = new MarketClient(url, http);
            MedicalEquipmentSupplier = new MedicalEquipmentSupplierClient(url, http);
            Organization = new OrganizationClient(url, http);
            Ownership = new OwnershipClient(url, http);
            Provider = new ProviderClient(url, http);
            ShortageArea = new ShortageAreaClient(url, http);
            Source = new SourceClient(url, http);
            Staffing = new StaffingClient(url, http);
            Taxonomy = new TaxonomyClient(url, http);
            VaFacility = new VaFacilityClient(url, http);
        }

        public IAreaClient Area { get; }
        public IFacilityClient Facility { get; }
        public IFeatureClient Feature { get; }
        public IFeeScheduleClient FeeSchedule { get; }
        public IHealthClient Health { get; }
        public IImportRunClient ImportRun { get; }
        public ILandingClient Landing { get; }
        public IMapPointClient MapPoint { get; }
        public IMarketClient Market { get; }
        public IMedicalEquipmentSupplierClient MedicalEquipmentSupplier { get; }
        public IOrganizationClient Organization { get; }
        public IOwnershipClient Ownership { get; }
        public IProviderClient Provider { get; }
        public IShortageAreaClient ShortageArea { get; }
        public ISourceClient Source { get; }
        public IStaffingClient Staffing { get; }
        public ITaxonomyClient Taxonomy { get; }
        public IVaFacilityClient VaFacility { get; }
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
