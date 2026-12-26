namespace Nullref.NpiData.MockData;

/// <summary>
/// Identifiers of the fixed CMS enrichment fixtures (clinician profile, groups, facilities), by name, like <see cref="MockNpis"/>.
/// Only some of the fixed providers have any: the rest stand for NPIs CMS has no record of, so the "absent is not negative" paths are testable.
/// </summary>
public static class MockEnrichment
{
    /// <summary>A hospital in the facility lookup (GA, 4 stars). SMITH Jane, SMITH John and PATEL Anil are affiliated with it.</summary>
    public const string PeachtreeGeneralCcn = "110001";

    /// <summary>A long-term care hospital in the lookup, no star rating. SMITH Jane is affiliated.</summary>
    public const string DecaturLtacCcn = "112002";

    /// <summary>An inpatient rehab facility in the lookup (TX). PATEL Anil and OKAFOR Chidi are affiliated.</summary>
    public const string HoustonRehabCcn = "113004";

    /// <summary>A CCN that providers are affiliated with but the facility lookup has no row for (the name stays null). OKAFOR Chidi.</summary>
    public const string UnlistedCcn = "149999";

    /// <summary>The group PAC ID of PEACHTREE FAMILY CARE (SMITH Jane, SMITH John, PATEL Anil).</summary>
    /// <summary>The PAC ID of the holding company CMS lists as owner of both the Peachtree General and the Decatur enrollment (plan X6.2), so it has one other enrollment.</summary>
    public const string SharedOwnerPacId = "0100000001";

    /// <summary>The PAC ID of a private equity owner of the Peachtree General enrollment (indirect, 40%).</summary>
    public const string PrivateEquityOwnerPacId = "0100000002";

    /// <summary>The NPI on the Decatur enrollment: no provider with it is loaded, so the facility page shows no profile link.</summary>
    public const string DecaturEnrollmentNpi = "1111111112";

    public const string PeachtreeGroupPacId = "2222222222";

    /// <summary>The group PAC ID of DECATUR CLINIC (SMITH Jane only).</summary>
    public const string DecaturGroupPacId = "3333333333";

    /// <summary>The medical school of SMITH Jane (graduated 2005) and PATEL Anil (1998).</summary>
    public const string EmorySchool = "EMORY UNIVERSITY SCHOOL OF MEDICINE";
}
