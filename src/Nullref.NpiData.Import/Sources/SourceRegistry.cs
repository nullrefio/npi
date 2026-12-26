namespace Nullref.NpiData.Import.Sources;

/// <summary>Every source the command line knows, by name (<c>--Source=OigLeie</c>). A new source is one line here plus its mapper.</summary>
public static class SourceRegistry
{
    private static readonly List<IImportSource> Sources =
    [
        NppesSource.Full,
        NppesSource.Weekly,
        CmsCliniciansSource.Instance,
        CmsFacilityAffiliationSource.Instance,
        CmsFacilityEnrollmentSource.Instance,
        CmsFacilityOwnersSource.Instance,
        CmsHospitalCostReportSource.Instance,
        CmsPbjNurseStaffingSource.Instance,
        CmsNursingHomeProviderInfoSource.Instance,
        CmsPpefReassignmentSource.Instance,
        CmsPpefPracticeLocationSource.Instance,
        CmsPpefSecondarySpecialtySource.Instance,
        CmsPpefAdditionalNpiSource.Instance,
        OigLeieSource.Instance,
        GsaSamExclusionsSource.Instance,
        StateMedicaidNySource.Instance,
        StateMedicaidAzSource.Instance,
        StateMedicaidIaSource.Instance,
        StateMedicaidMaSource.Instance,
        StateMedicaidMdSource.Instance,
        CmsPublicEnrollmentSource.Instance,
        CmsOrderReferringSource.Instance,
        CmsOptOutSource.Instance,
        CmsOtpProvidersSource.Instance,
        CmsMipsClinicianSource.Instance,
        CmsTaxonomyCrosswalkSource.Instance,
        CmsRevokedSource.Instance,
        CmsPendingPhysicianSource.Instance,
        CmsPendingNonPhysicianSource.Instance,
        CmsRevalidationDueSource.Instance,
        CmsDmeSuppliersSource.Instance,
        CmsUtilizationByProviderSource.Instance,
        CmsUtilizationByServiceSource.Instance,
        CmsPartDByProviderSource.Instance,
        CmsFacilitySource.Instance,
        CensusZctaCountySource.Instance,
        CensusAcsSource.Instance,
        CensusCbsaDelineationSource.Instance,
        BlsOewsSource.Instance,
        HrsaHpsaSource.Instance,
        HrsaMuaPSource.Instance,
        HrsaHealthCenterSitesSource.Instance,
        Hrsa340BSource.Instance,
        VaFacilitiesSource.Instance,
        CmsOpenPaymentsGeneralSource.Instance,
        CmsOpenPaymentsResearchSource.Instance,
        CmsOpenPaymentsOwnershipSource.Instance,
        StateBoardTxSource.Instance,
        StateBoardCaSource.Instance,
        StateBoardWaSource.Instance,
        StateBoardDeSource.Instance,
        NppesPracticeLocationSource.Instance,
        NppesOtherNameSource.Instance,
        NppesEndpointSource.Instance,
    ];

    public static IReadOnlyList<IImportSource> All => Sources;

    public static IImportSource? Find(string? name) =>
        Sources.FirstOrDefault(x => string.Equals(x.Name, name, StringComparison.OrdinalIgnoreCase));

    /// <summary>Registers a source (tests use this for a stub source).</summary>
    internal static void Register(IImportSource source)
    {
        if (Find(source.Name) is null)
        {
            Sources.Add(source);
        }
    }
}
