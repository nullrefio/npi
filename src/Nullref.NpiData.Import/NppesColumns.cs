namespace Nullref.NpiData.Import;

/// <summary>
/// The NPPES monthly file header (V.2, 330 columns, verified against the real file), and the old
/// names CMS has used for some of them. <b>Every</b> column is listed, kept or not, so the importer
/// knows the whole contract: adding a column to the model later is an entity property, a mapper line
/// and a migration (SCHEMA.md), never a header change.
/// </summary>
public static class NppesColumns
{
    public const int TaxonomySlots = 15;
    public const int IdentifierSlots = 50;
    public const int Count = 330;

    /// <summary>Old header name to current header name.</summary>
    public static readonly IReadOnlyDictionary<string, string> Aliases = new Dictionary<string, string>(StringComparer.Ordinal)
    {
        ["Provider Gender Code"] = Sex,
    };

    public const string Npi = "NPI";
    public const string EntityType = "Entity Type Code";
    public const string ReplacementNpi = "Replacement NPI";
    public const string Ein = "Employer Identification Number (EIN)";
    public const string OrganizationName = "Provider Organization Name (Legal Business Name)";
    public const string LastName = "Provider Last Name (Legal Name)";
    public const string FirstName = "Provider First Name";
    public const string MiddleName = "Provider Middle Name";
    public const string NamePrefix = "Provider Name Prefix Text";
    public const string NameSuffix = "Provider Name Suffix Text";
    public const string Credential = "Provider Credential Text";
    public const string OtherOrganizationName = "Provider Other Organization Name";
    public const string OtherOrganizationNameType = "Provider Other Organization Name Type Code";
    public const string OtherLastName = "Provider Other Last Name";
    public const string OtherFirstName = "Provider Other First Name";
    public const string OtherMiddleName = "Provider Other Middle Name";
    public const string OtherNamePrefix = "Provider Other Name Prefix Text";
    public const string OtherNameSuffix = "Provider Other Name Suffix Text";
    public const string OtherCredential = "Provider Other Credential Text";
    public const string OtherLastNameType = "Provider Other Last Name Type Code";

    public const string MailingLine1 = "Provider First Line Business Mailing Address";
    public const string MailingLine2 = "Provider Second Line Business Mailing Address";
    public const string MailingCity = "Provider Business Mailing Address City Name";
    public const string MailingState = "Provider Business Mailing Address State Name";
    public const string MailingPostalCode = "Provider Business Mailing Address Postal Code";
    public const string MailingCountry = "Provider Business Mailing Address Country Code (If outside U.S.)";
    public const string MailingPhone = "Provider Business Mailing Address Telephone Number";
    public const string MailingFax = "Provider Business Mailing Address Fax Number";

    public const string PracticeLine1 = "Provider First Line Business Practice Location Address";
    public const string PracticeLine2 = "Provider Second Line Business Practice Location Address";
    public const string PracticeCity = "Provider Business Practice Location Address City Name";
    public const string PracticeState = "Provider Business Practice Location Address State Name";
    public const string PracticePostalCode = "Provider Business Practice Location Address Postal Code";
    public const string PracticeCountry = "Provider Business Practice Location Address Country Code (If outside U.S.)";
    public const string PracticePhone = "Provider Business Practice Location Address Telephone Number";
    public const string PracticeFax = "Provider Business Practice Location Address Fax Number";

    public const string EnumerationDate = "Provider Enumeration Date";
    public const string LastUpdateDate = "Last Update Date";
    public const string DeactivationReason = "NPI Deactivation Reason Code";
    public const string DeactivationDate = "NPI Deactivation Date";
    public const string ReactivationDate = "NPI Reactivation Date";
    public const string Sex = "Provider Sex Code";

    public const string OfficialLastName = "Authorized Official Last Name";
    public const string OfficialFirstName = "Authorized Official First Name";
    public const string OfficialMiddleName = "Authorized Official Middle Name";
    public const string OfficialTitle = "Authorized Official Title or Position";
    public const string OfficialPhone = "Authorized Official Telephone Number";

    public const string IsSoleProprietor = "Is Sole Proprietor";
    public const string IsOrganizationSubpart = "Is Organization Subpart";
    public const string ParentOrganizationLbn = "Parent Organization LBN";
    public const string ParentOrganizationTin = "Parent Organization TIN";
    public const string OfficialNamePrefix = "Authorized Official Name Prefix Text";
    public const string OfficialNameSuffix = "Authorized Official Name Suffix Text";
    public const string OfficialCredential = "Authorized Official Credential Text";
    public const string CertificationDate = "Certification Date";

    public static string TaxonomyCode(int n) => $"Healthcare Provider Taxonomy Code_{n}";
    public static string LicenseNumber(int n) => $"Provider License Number_{n}";
    public static string LicenseState(int n) => $"Provider License Number State Code_{n}";
    public static string PrimarySwitch(int n) => $"Healthcare Provider Primary Taxonomy Switch_{n}";
    public static string OtherIdentifier(int n) => $"Other Provider Identifier_{n}";
    public static string OtherIdentifierType(int n) => $"Other Provider Identifier Type Code_{n}";
    public static string OtherIdentifierState(int n) => $"Other Provider Identifier State_{n}";
    public static string OtherIdentifierIssuer(int n) => $"Other Provider Identifier Issuer_{n}";
    public static string TaxonomyGroup(int n) => $"Healthcare Provider Taxonomy Group_{n}";

    /// <summary>All 330 header names, in file order.</summary>
    public static readonly IReadOnlyList<string> Expected = Build();

    private static List<string> Build()
    {
        var list = new List<string>(Count)
        {
            Npi, EntityType, ReplacementNpi, Ein, OrganizationName, LastName, FirstName, MiddleName, NamePrefix, NameSuffix,
            Credential, OtherOrganizationName, OtherOrganizationNameType, OtherLastName, OtherFirstName, OtherMiddleName,
            OtherNamePrefix, OtherNameSuffix, OtherCredential, OtherLastNameType,
            MailingLine1, MailingLine2, MailingCity, MailingState, MailingPostalCode, MailingCountry, MailingPhone, MailingFax,
            PracticeLine1, PracticeLine2, PracticeCity, PracticeState, PracticePostalCode, PracticeCountry, PracticePhone, PracticeFax,
            EnumerationDate, LastUpdateDate, DeactivationReason, DeactivationDate, ReactivationDate, Sex,
            OfficialLastName, OfficialFirstName, OfficialMiddleName, OfficialTitle, OfficialPhone,
        };
        for (var n = 1; n <= TaxonomySlots; n++)
        {
            list.Add(TaxonomyCode(n));
            list.Add(LicenseNumber(n));
            list.Add(LicenseState(n));
            list.Add(PrimarySwitch(n));
        }

        for (var n = 1; n <= IdentifierSlots; n++)
        {
            list.Add(OtherIdentifier(n));
            list.Add(OtherIdentifierType(n));
            list.Add(OtherIdentifierState(n));
            list.Add(OtherIdentifierIssuer(n));
        }

        list.AddRange([IsSoleProprietor, IsOrganizationSubpart, ParentOrganizationLbn, ParentOrganizationTin, OfficialNamePrefix, OfficialNameSuffix, OfficialCredential]);
        for (var n = 1; n <= TaxonomySlots; n++)
        {
            list.Add(TaxonomyGroup(n));
        }

        list.Add(CertificationDate);
        return list;
    }
}
