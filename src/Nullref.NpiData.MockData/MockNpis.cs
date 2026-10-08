namespace Nullref.NpiData.MockData;

/// <summary>
/// The NPIs of the fixed fixture providers, by name. Every one passes the NPI check digit
/// (<see cref="NpiValidator"/>), so the services accept them. Tests refer to a provider through these
/// names, never through a literal NPI.
/// </summary>
public static class MockNpis
{
    private static string Make(int n) => NpiValidator.Complete($"100000{n:000}");

    /// <summary>SMITH, Jane A, MD. Individual, Atlanta GA 30342, primary Family Medicine, GA license 12345.</summary>
    public static readonly string SmithJane = Make(1);

    /// <summary>SMITH, John, D.O. Atlanta GA 30303; Cardiovascular Disease primary plus Internal Medicine; GA and FL licenses.</summary>
    public static readonly string SmithJohn = Make(2);

    /// <summary>JONES, Maria, N.P. Austin TX 78701; Nurse Practitioner (Family).</summary>
    public static readonly string JonesMaria = Make(3);

    /// <summary>WILLIAMS-BROWN, Ann, MD. Chicago IL 60601; former name WILLIS.</summary>
    public static readonly string WilliamsBrownAnn = Make(4);

    /// <summary>TAYLOR, Alex, P.T. Seattle WA 98101; sex X (not specified).</summary>
    public static readonly string TaylorAlex = Make(5);

    /// <summary>LEE, Sam. Seattle WA 98109; sex not stated, no credential.</summary>
    public static readonly string LeeSam = Make(6);

    /// <summary>ACME PRIMARY CARE LLC. Organization, Austin TX 78701; authorized official JONES, Bob.</summary>
    public static readonly string AcmePrimaryCare = Make(7);

    /// <summary>GENERAL HOSPITAL OF ATLANTA. Organization, Atlanta GA 30303; mailing address in Marietta GA 30060.</summary>
    public static readonly string GeneralHospital = Make(8);

    /// <summary>MAIN STREET PHARMACY. Organization, Miami FL 33101.</summary>
    public static readonly string MainStreetPharmacy = Make(9);

    /// <summary>ADAMS, Carl, MD. Deactivated 2020-06-30, never reactivated.</summary>
    public static readonly string AdamsCarlDeactivated = Make(10);

    /// <summary>BAKER, Dana, MD. Deactivated 2019-01-01, reactivated 2020-02-02: active.</summary>
    public static readonly string BakerDanaReactivated = Make(11);

    /// <summary>A deactivated NPI that NPPES publishes with only the NPI and the deactivation date.</summary>
    public static readonly string DeactivatedNpiOnly = Make(12);

    /// <summary>MULLER, Hans, MD. Practice in Toronto ON, Canada.</summary>
    public static readonly string MullerHansForeign = Make(13);

    /// <summary>DAVIS, Priya, MD. Practice Denver CO 80202, mailing Boulder CO 80301.</summary>
    public static readonly string DavisPriyaTwoAddresses = Make(14);

    /// <summary>GARCIA, Luis, MD. Three taxonomy slots, the primary one is slot 2 (Pediatrics).</summary>
    public static readonly string GarciaLuisThreeTaxonomies = Make(15);

    /// <summary>SMITH, Robert, MD. Dallas TX 75201; Family Medicine. Same last name as two others, other state.</summary>
    public static readonly string SmithRobertDallas = Make(16);

    /// <summary>PATEL, Anil, credential written <c>MD</c> (no punctuation). Atlanta GA 30342.</summary>
    public static readonly string PatelAnilMd = Make(17);

    /// <summary>NGUYEN, Linh, credential written <c>M.D.</c>. Houston TX 77002.</summary>
    public static readonly string NguyenLinhMdDots = Make(18);

    /// <summary>O'CONNOR-SMITH, Patrick Michael III. Boston MA 02101.</summary>
    public static readonly string OConnorSmithPatrick = Make(19);

    /// <summary>WRIGHT, Eve, MD. Atlanta GA; no taxonomy slots at all.</summary>
    public static readonly string WrightEveNoTaxonomy = Make(20);

    /// <summary>SMITHERS, Alan, MD. Atlanta GA 30303; Family Medicine. Starts with SMITH but is not SMITH.</summary>
    public static readonly string SmithersAlan = Make(21);

    /// <summary>KIM, Grace, MD. Houston TX 77002; Cardiovascular Disease primary.</summary>
    public static readonly string KimGraceCardio = Make(22);

    /// <summary>KIM, Daniel, MD. Houston TX 77030; Pediatrics.</summary>
    public static readonly string KimDanielPeds = Make(23);

    /// <summary>OKAFOR, Chidi, MD. Houston TX 77002; Family Medicine; enumerated 2024-03-15, updated 2026-04-01.</summary>
    public static readonly string OkaforChidiRecent = Make(24);

    /// <summary>ROSSI, Marco, MD. Boston MA 02101; Neurology; GA license 99001.</summary>
    public static readonly string RossiMarcoNeurology = Make(25);

    /// <summary>The number of fixed fixture providers.</summary>
    public const int FixedProviderCount = 25;
}
