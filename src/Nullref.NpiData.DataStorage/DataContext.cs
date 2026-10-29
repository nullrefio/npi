using Nullref.Common.EFFunctional;

namespace Nullref.NpiData.DataStorage;

public class DataContext : Nullref.EFCore.Extensions.ContextBase
{
#if DEBUG
    private static readonly bool ValidateData = true;
#else
    private static readonly bool ValidateData = false;
#endif

    public DataContext(IContextStartup startup, DbContextOptions options) : base(startup, options)
    {
        ChangeTracker.LazyLoadingEnabled = false;
    }

    public virtual DbSet<Provider> Provider { get; protected set; } = null!;
    public virtual DbSet<ProviderTaxonomy> ProviderTaxonomy { get; protected set; } = null!;
    public virtual DbSet<Taxonomy> Taxonomy { get; protected set; } = null!;
    public virtual DbSet<ImportRun> ImportRun { get; protected set; } = null!;
    public virtual DbSet<ImportRunError> ImportRunError { get; protected set; } = null!;
    public virtual DbSet<ProviderClinicianProfile> ProviderClinicianProfile { get; protected set; } = null!;
    public virtual DbSet<ProviderGroupAffiliation> ProviderGroupAffiliation { get; protected set; } = null!;
    public virtual DbSet<ProviderFacilityAffiliation> ProviderFacilityAffiliation { get; protected set; } = null!;
    public virtual DbSet<ProviderExclusion> ProviderExclusion { get; protected set; } = null!;
    public virtual DbSet<ProviderSamExclusion> ProviderSamExclusion { get; protected set; } = null!;
    public virtual DbSet<ProviderStateMedicaidExclusion> ProviderStateMedicaidExclusion { get; protected set; } = null!;
    public virtual DbSet<ProviderPracticeLocation> ProviderPracticeLocation { get; protected set; } = null!;
    public virtual DbSet<ProviderOtherName> ProviderOtherName { get; protected set; } = null!;
    public virtual DbSet<ProviderEndpoint> ProviderEndpoint { get; protected set; } = null!;
    public virtual DbSet<ProviderMedicareEnrollment> ProviderMedicareEnrollment { get; protected set; } = null!;
    public virtual DbSet<ProviderOrderReferring> ProviderOrderReferring { get; protected set; } = null!;
    public virtual DbSet<ProviderOtpEnrollment> ProviderOtpEnrollment { get; protected set; } = null!;
    public virtual DbSet<ProviderMipsScore> ProviderMipsScore { get; protected set; } = null!;
    public virtual DbSet<MedicareSpecialtyTaxonomy> MedicareSpecialtyTaxonomy { get; protected set; } = null!;
    public virtual DbSet<ProviderOptOut> ProviderOptOut { get; protected set; } = null!;
    public virtual DbSet<ProviderRevocation> ProviderRevocation { get; protected set; } = null!;
    public virtual DbSet<ProviderMedicarePending> ProviderMedicarePending { get; protected set; } = null!;
    public virtual DbSet<ProviderRevalidationDue> ProviderRevalidationDue { get; protected set; } = null!;
    public virtual DbSet<MedicalEquipmentSupplier> MedicalEquipmentSupplier { get; protected set; } = null!;
    public virtual DbSet<MedicalEquipmentSupplierCategory> MedicalEquipmentSupplierCategory { get; protected set; } = null!;
    public virtual DbSet<ProviderPracticeSummary> ProviderPracticeSummary { get; protected set; } = null!;
    public virtual DbSet<ProviderDisplaySuppression> ProviderDisplaySuppression { get; protected set; } = null!;
    public virtual DbSet<ProviderChange> ProviderChange { get; protected set; } = null!;
    public virtual DbSet<ProviderPartDSummary> ProviderPartDSummary { get; protected set; } = null!;
    public virtual DbSet<ZipGeo> ZipGeo { get; protected set; } = null!;
    public virtual DbSet<ZipCounty> ZipCounty { get; protected set; } = null!;
    public virtual DbSet<AreaDemographics> AreaDemographics { get; protected set; } = null!;
    public virtual DbSet<CountyCbsa> CountyCbsa { get; protected set; } = null!;
    public virtual DbSet<AreaProviderSupply> AreaProviderSupply { get; protected set; } = null!;
    public virtual DbSet<LandingCity> LandingCity { get; protected set; } = null!;
    public virtual DbSet<LandingSpecialtyArea> LandingSpecialtyArea { get; protected set; } = null!;
    public virtual DbSet<ProviderBillingOrganization> ProviderBillingOrganization { get; protected set; } = null!;
    public virtual DbSet<MarketSupply> MarketSupply { get; protected set; } = null!;
    public virtual DbSet<RegistrationMonth> RegistrationMonth { get; protected set; } = null!;
    public virtual DbSet<ProviderSignal> ProviderSignal { get; protected set; } = null!;
    public virtual DbSet<HospitalCostReport> HospitalCostReport { get; protected set; } = null!;
    public virtual DbSet<NursingHomeStaffing> NursingHomeStaffing { get; protected set; } = null!;
    public virtual DbSet<NursingHomeProfile> NursingHomeProfile { get; protected set; } = null!;
    public virtual DbSet<OccupationWage> OccupationWage { get; protected set; } = null!;
    public virtual DbSet<FeeScheduleLocality> FeeScheduleLocality { get; protected set; } = null!;
    public virtual DbSet<FeeScheduleLocalityCounty> FeeScheduleLocalityCounty { get; protected set; } = null!;
    public virtual DbSet<FeeScheduleRate> FeeScheduleRate { get; protected set; } = null!;
    public virtual DbSet<Facility340BEntity> Facility340BEntity { get; protected set; } = null!;
    public virtual DbSet<VaFacility> VaFacility { get; protected set; } = null!;
    public virtual DbSet<ShortageArea> ShortageArea { get; protected set; } = null!;
    public virtual DbSet<UnderservedArea> UnderservedArea { get; protected set; } = null!;
    public virtual DbSet<HealthCenterSite> HealthCenterSite { get; protected set; } = null!;
    public virtual DbSet<StateLicense> StateLicense { get; protected set; } = null!;
    public virtual DbSet<ProviderTopService> ProviderTopService { get; protected set; } = null!;
    public virtual DbSet<ProviderIndustryPayment> ProviderIndustryPayment { get; protected set; } = null!;
    public virtual DbSet<Facility> Facility { get; protected set; } = null!;
    public virtual DbSet<FacilityEnrollment> FacilityEnrollment { get; protected set; } = null!;
    public virtual DbSet<FacilityOwner> FacilityOwner { get; protected set; } = null!;
    public virtual DbSet<MedicareReassignment> MedicareReassignment { get; protected set; } = null!;
    public virtual DbSet<MedicareEnrollmentLocation> MedicareEnrollmentLocation { get; protected set; } = null!;
    public virtual DbSet<MedicareEnrollmentSpecialty> MedicareEnrollmentSpecialty { get; protected set; } = null!;
    public virtual DbSet<MedicareAdditionalNpi> MedicareAdditionalNpi { get; protected set; } = null!;

    protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder)
    {
        optionsBuilder.UseLazyLoadingProxies(false);
        optionsBuilder.UseSnakeCaseNamingConvention();
        base.OnConfiguring(optionsBuilder);
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasCollation(DatabaseConstantValues.CollationName, locale: "en-u-ks-primary", provider: "icu", deterministic: false);
        modelBuilder.UseCollation(DatabaseConstantValues.CollationName);

        modelBuilder.ApplyIgnoreConfigurations([System.Reflection.Assembly.GetExecutingAssembly()]);
        modelBuilder.ApplyConfigurationsFromAssembly(System.Reflection.Assembly.GetExecutingAssembly());

        base.OnModelCreating(modelBuilder);

        // ContextBase resets value generation on every column it does not know about, which would make EF insert 0 into the identity
        // ALWAYS column of provider_change. Set again after it ran so EF leaves the cursor to the database.
        modelBuilder.Entity<ProviderChange>().Property(x => x.Sequence).ValueGeneratedOnAdd();
    }

    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
    {
        configurationBuilder.Properties<string>().UseCollation(DatabaseConstantValues.CollationName);

        // Set all floating point precision to numeric(18,4). The NPI model has no such columns today;
        // the convention stays so one added later cannot silently become double precision.
        const string NumericSetting = "numeric(18,4)";
        configurationBuilder.Properties<decimal>().HaveColumnType(NumericSetting);
        configurationBuilder.Properties<decimal?>().HaveColumnType(NumericSetting);
        configurationBuilder.Properties<double>().HaveColumnType(NumericSetting);
        configurationBuilder.Properties<double?>().HaveColumnType(NumericSetting);
        configurationBuilder.Properties<Single>().HaveColumnType(NumericSetting);
        configurationBuilder.Properties<Single?>().HaveColumnType(NumericSetting);
        configurationBuilder.Properties<float>().HaveColumnType(NumericSetting);
        configurationBuilder.Properties<float?>().HaveColumnType(NumericSetting);
    }

    public override int SaveChanges(bool acceptAllChangesOnSuccess)
    {
        Validate();
        return base.SaveChanges(acceptAllChangesOnSuccess);
    }

    public override Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess, CancellationToken cancellationToken = default)
    {
        Validate();
        return base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
    }

    /// <summary>
    /// Debug builds refuse to save <see cref="DateTime.MinValue"/>, an unspecified-kind
    /// <see cref="DateTime"/> or <see cref="Guid.Empty"/> on any tracked entity.
    /// </summary>
    private void Validate()
    {
        if (!ValidateData)
        {
            return;
        }

        var list = ChangeTracker.Entries().Select(x => x.Entity).Cast<IEntity>().ToList();
        EntityDebugValidator.ValidateDates(list);
        EntityDebugValidator.ValidateGuids(list);
    }
}
