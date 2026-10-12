using Nullref.NpiData.DataStorage.Entity;

namespace Nullref.NpiData.Import;

/// <summary>A row that cannot be imported. The importer records it and moves on; it never stops the run.</summary>
public sealed class RowRejectedException(string message, string? npi = null) : Exception(message)
{
    public string? Npi { get; } = npi;
}

/// <summary>
/// Turns one raw NPPES record (330 strings) into an <see cref="NppesProvider"/>: picks the kept columns,
/// cleans them, derives the search columns and the source hash. Not thread safe (it counts truncations).
/// </summary>
internal sealed class NppesRowMapper(NppesHeader header)
{
    /// <summary>The maximum length of every kept text column, by NPPES column name. One source for mapper and profile.</summary>
    public static readonly IReadOnlyDictionary<string, int> TextLimits = new Dictionary<string, int>(StringComparer.Ordinal)
    {
        [NppesColumns.LastName] = Provider.MaxLengthValues.LastName,
        [NppesColumns.FirstName] = Provider.MaxLengthValues.FirstName,
        [NppesColumns.MiddleName] = Provider.MaxLengthValues.MiddleName,
        [NppesColumns.NameSuffix] = Provider.MaxLengthValues.NameSuffix,
        [NppesColumns.OrganizationName] = Provider.MaxLengthValues.OrganizationName,
        [NppesColumns.Credential] = Provider.MaxLengthValues.Credential,
        [NppesColumns.OtherLastName] = Provider.MaxLengthValues.OtherLastName,
        [NppesColumns.OtherFirstName] = Provider.MaxLengthValues.OtherFirstName,
        [NppesColumns.PracticeLine1] = Provider.MaxLengthValues.PracticeAddressLine1,
        [NppesColumns.PracticeLine2] = Provider.MaxLengthValues.PracticeAddressLine2,
        [NppesColumns.PracticeCity] = Provider.MaxLengthValues.PracticeCity,
        [NppesColumns.PracticeState] = Provider.MaxLengthValues.PracticeState,
        [NppesColumns.PracticePostalCode] = Provider.MaxLengthValues.PracticePostalCode,
        [NppesColumns.PracticeCountry] = Provider.MaxLengthValues.PracticeCountryCode,
        [NppesColumns.PracticePhone] = Provider.MaxLengthValues.PracticePhone,
        [NppesColumns.MailingLine1] = Provider.MaxLengthValues.MailingAddressLine1,
        [NppesColumns.MailingLine2] = Provider.MaxLengthValues.MailingAddressLine2,
        [NppesColumns.MailingCity] = Provider.MaxLengthValues.MailingCity,
        [NppesColumns.MailingState] = Provider.MaxLengthValues.MailingState,
        [NppesColumns.MailingPostalCode] = Provider.MaxLengthValues.MailingPostalCode,
        [NppesColumns.MailingPhone] = Provider.MaxLengthValues.MailingPhone,
        [NppesColumns.OfficialFirstName] = Provider.MaxLengthValues.AuthorizedOfficialFirstName,
        [NppesColumns.OfficialLastName] = Provider.MaxLengthValues.AuthorizedOfficialLastName,
        [NppesColumns.OfficialTitle] = Provider.MaxLengthValues.AuthorizedOfficialTitle,
        [NppesColumns.OfficialPhone] = Provider.MaxLengthValues.AuthorizedOfficialPhone,
    };

    private readonly Dictionary<string, int> _truncations = new(StringComparer.Ordinal);
    private readonly int[] _taxonomyCode = Enumerable.Range(1, NppesColumns.TaxonomySlots).Select(n => header[NppesColumns.TaxonomyCode(n)]).ToArray();
    private readonly int[] _licenseNumber = Enumerable.Range(1, NppesColumns.TaxonomySlots).Select(n => header[NppesColumns.LicenseNumber(n)]).ToArray();
    private readonly int[] _licenseState = Enumerable.Range(1, NppesColumns.TaxonomySlots).Select(n => header[NppesColumns.LicenseState(n)]).ToArray();
    private readonly int[] _primary = Enumerable.Range(1, NppesColumns.TaxonomySlots).Select(n => header[NppesColumns.PrimarySwitch(n)]).ToArray();

    /// <summary>How many values were cut to fit a column, by NPPES column name.</summary>
    public IReadOnlyDictionary<string, int> Truncations => _truncations;

    public NppesProvider Map(IReadOnlyList<string> row)
    {
        if (row.Count != header.ColumnCount)
        {
            throw new RowRejectedException($"The row has {row.Count} columns, expected {header.ColumnCount}.");
        }

        var npi = Normalizer.Clean(row[header[NppesColumns.Npi]]);
        if (npi is null || npi.Length != 10 || !npi.All(char.IsAsciiDigit))
        {
            throw new RowRejectedException($"'{npi}' is not a 10 digit NPI.", npi?.Length <= 10 ? npi : null);
        }

        try
        {
            return MapCore(row, npi);
        }
        catch (FormatException ex)
        {
            throw new RowRejectedException(ex.Message, npi);
        }
    }

    private NppesProvider MapCore(IReadOnlyList<string> row, string npi)
    {
        string? Text(string column)
        {
            var value = Normalizer.Clean(row[header[column]], TextLimits[column], out var cut);
            Note(cut, column);
            return value;
        }

        string? Name(string column, bool isSuffix = false)
        {
            var value = Normalizer.Name(row[header[column]], TextLimits[column], out var cut, isSuffix);
            Note(cut, column);
            return value;
        }

        string? Digits(string column)
        {
            var value = Normalizer.Digits(row[header[column]], TextLimits[column], out var cut);
            Note(cut, column);
            return value;
        }

        DateTime? Date(string column)
        {
            try
            {
                return Normalizer.ParseDate(row[header[column]]);
            }
            catch (FormatException ex)
            {
                throw new FormatException($"{column}: {ex.Message}");
            }
        }

        var entityType = Normalizer.Clean(row[header[NppesColumns.EntityType]]) switch
        {
            null => NpiEntityTypeConstants.Unknown,
            "1" => NpiEntityTypeConstants.Individual,
            "2" => NpiEntityTypeConstants.Organization,
            var other => throw new FormatException($"Entity Type Code '{other}' is not 1 or 2."),
        };

        var sex = Normalizer.Clean(row[header[NppesColumns.Sex]])?.ToUpperInvariant() switch
        {
            null => ProviderSexConstants.Unknown,
            "M" => ProviderSexConstants.Male,
            "F" => ProviderSexConstants.Female,
            "X" => ProviderSexConstants.NotSpecified,
            // NPPES publishes U for a few thousand providers (1,420 in the 2026-09 full file); the enum documents it as "NPPES U or blank".
            "U" => ProviderSexConstants.Unknown,
            var other => throw new FormatException($"Provider Sex Code '{other}' is not M, F, X or U."),
        };

        ProviderOtherNameTypeConstants? otherNameType = Normalizer.Clean(row[header[NppesColumns.OtherLastNameType]]) switch
        {
            null => null,
            "1" => ProviderOtherNameTypeConstants.FormerName,
            "2" => ProviderOtherNameTypeConstants.ProfessionalName,
            "3" => ProviderOtherNameTypeConstants.DoingBusinessAs,
            "4" => ProviderOtherNameTypeConstants.FormerLegalBusinessName,
            "5" => ProviderOtherNameTypeConstants.Other,
            var other => throw new FormatException($"Provider Other Last Name Type Code '{other}' is not 1 to 5."),
        };

        var credential = Text(NppesColumns.Credential);
        var practicePostal = Text(NppesColumns.PracticePostalCode);
        var practiceCountry = Text(NppesColumns.PracticeCountry);

        var taxonomies = new List<NppesTaxonomy>(2);
        string? primaryCode = null;
        for (var i = 0; i < NppesColumns.TaxonomySlots; i++)
        {
            var code = Normalizer.Clean(row[_taxonomyCode[i]], ProviderTaxonomy.MaxLengthValues.TaxonomyCode, out var cutCode);
            if (code is null)
            {
                continue;
            }

            Note(cutCode, "Taxonomy Code");
            var licenseNumber = Normalizer.Clean(row[_licenseNumber[i]], ProviderTaxonomy.MaxLengthValues.LicenseNumber, out var cutLicense);
            Note(cutLicense, "License Number");
            var licenseState = Normalizer.Clean(row[_licenseState[i]], ProviderTaxonomy.MaxLengthValues.LicenseStateCode, out var cutState);
            Note(cutState, "License State");
            var isPrimary = string.Equals(Normalizer.Clean(row[_primary[i]]), "Y", StringComparison.OrdinalIgnoreCase);
            taxonomies.Add(new NppesTaxonomy(i + 1, code, licenseNumber, licenseState, isPrimary));
            if (isPrimary && primaryCode is null)
            {
                primaryCode = code;
            }
        }

        var provider = new NppesProvider
        {
            Npi = npi,
            EntityType = entityType,
            LastName = Name(NppesColumns.LastName),
            FirstName = Name(NppesColumns.FirstName),
            MiddleName = Name(NppesColumns.MiddleName),
            NameSuffix = Name(NppesColumns.NameSuffix, isSuffix: true),
            OrganizationName = Text(NppesColumns.OrganizationName),
            Credential = credential,
            CredentialNormalized = Normalizer.CredentialNormalized(credential, Provider.MaxLengthValues.CredentialNormalized),
            Sex = sex,
            OtherLastName = Name(NppesColumns.OtherLastName),
            OtherFirstName = Name(NppesColumns.OtherFirstName),
            OtherNameType = otherNameType,
            PracticeAddressLine1 = Text(NppesColumns.PracticeLine1),
            PracticeAddressLine2 = Text(NppesColumns.PracticeLine2),
            PracticeCity = Text(NppesColumns.PracticeCity),
            PracticeState = Text(NppesColumns.PracticeState),
            PracticePostalCode = practicePostal,
            PracticePostalCode5 = Normalizer.PostalCode5(practicePostal, practiceCountry),
            PracticeCountryCode = practiceCountry,
            PracticePhone = Digits(NppesColumns.PracticePhone),
            MailingAddressLine1 = Text(NppesColumns.MailingLine1),
            MailingAddressLine2 = Text(NppesColumns.MailingLine2),
            MailingCity = Text(NppesColumns.MailingCity),
            MailingState = Text(NppesColumns.MailingState),
            MailingPostalCode = Text(NppesColumns.MailingPostalCode),
            MailingPhone = Digits(NppesColumns.MailingPhone),
            AuthorizedOfficialFirstName = Name(NppesColumns.OfficialFirstName),
            AuthorizedOfficialLastName = Name(NppesColumns.OfficialLastName),
            AuthorizedOfficialTitle = Text(NppesColumns.OfficialTitle),
            AuthorizedOfficialPhone = Digits(NppesColumns.OfficialPhone),
            PrimaryTaxonomyCode = primaryCode,
            EnumerationDate = Date(NppesColumns.EnumerationDate),
            LastUpdateDate = Date(NppesColumns.LastUpdateDate),
            CertificationDate = Date(NppesColumns.CertificationDate),
            DeactivationDate = Date(NppesColumns.DeactivationDate),
            ReactivationDate = Date(NppesColumns.ReactivationDate),
            Taxonomies = taxonomies,
        };

        return provider with { SourceHash = SourceHasher.Compute(provider) };
    }

    private void Note(bool truncated, string column)
    {
        if (truncated)
        {
            _truncations[column] = _truncations.GetValueOrDefault(column) + 1;
        }
    }
}
