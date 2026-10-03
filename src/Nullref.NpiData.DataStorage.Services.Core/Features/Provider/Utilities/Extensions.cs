using NodaTime;
using Nullref.NpiData.DataStorage.Services.Core.Features.Provider.Models;
using Nullref.NpiData.DataStorage.Services.Core.Features.Taxonomy.Services;

namespace Nullref.NpiData.DataStorage.Services.Core.Features.Provider.Utilities;

public static class Extensions
{
    /// <summary>
    /// "LAST, First Middle Suffix" for a person (NPPES already writes names in capitals), the legal business
    /// name for an organisation, and the NPI for the rare row that has neither.
    /// </summary>
    public static string ToDisplayName(this DbEntity.Provider item)
    {
        string name;
        if (!string.IsNullOrWhiteSpace(item.LastName) || !string.IsNullOrWhiteSpace(item.FirstName))
        {
            var given = string.Join(' ', new[] { item.FirstName, item.MiddleName }.Where(x => !string.IsNullOrWhiteSpace(x)));
            var suffix = string.IsNullOrWhiteSpace(item.NameSuffix) ? string.Empty : $" {item.NameSuffix}";
            name = string.IsNullOrWhiteSpace(item.LastName)
                ? $"{given}{suffix}"
                : string.IsNullOrEmpty(given) ? $"{item.LastName}{suffix}" : $"{item.LastName}, {given}{suffix}";
        }
        else if (!string.IsNullOrWhiteSpace(item.OrganizationName))
        {
            name = item.OrganizationName;
        }
        else
        {
            name = item.Npi;
        }

        return name.Length > ModelMaxLengthValues.DisplayName ? name[..ModelMaxLengthValues.DisplayName] : name;
    }

    /// <summary>The list shape. <paramref name="taxonomyNames"/> names the primary taxonomy code (a miss leaves the name null).</summary>
    public static ProviderListModel ToListModel(this DbEntity.Provider item, IReadOnlyDictionary<string, string> taxonomyNames)
    {
        return new ProviderListModel
        {
            Npi = item.Npi,
            DisplayName = item.ToDisplayName(),
            EntityType = item.EntityType,
            LastName = item.LastName,
            FirstName = item.FirstName,
            OrganizationName = item.OrganizationName,
            Credential = item.Credential,
            Sex = item.Sex,
            PrimaryTaxonomyCode = item.PrimaryTaxonomyCode,
            PrimaryTaxonomy = item.PrimaryTaxonomyCode is { } code && taxonomyNames.TryGetValue(code, out var name) ? name : null,
            PracticeCity = item.PracticeCity,
            PracticeState = item.PracticeState,
            PracticePostalCode = item.PracticePostalCode,
            PracticePhone = item.PracticePhone,
            IsActive = item.IsActive,
            EnumerationDate = item.EnumerationDate.ToLocalDate(),
            LastUpdateDate = item.LastUpdateDate.ToLocalDate(),
        };
    }

    /// <summary>The detail shape: every stored field. <paramref name="taxonomyNames"/> names each taxonomy code.</summary>
    public static ProviderModel ToModel(
        this DbEntity.Provider item,
        IReadOnlyDictionary<string, TaxonomyNames> taxonomyNames,
        IReadOnlyDictionary<string, DbEntity.Facility>? facilities = null,
        int? currentYear = null)
    {
        var profile = item.ClinicianProfile;
        string? primaryName = item.PrimaryTaxonomyCode is { } code && taxonomyNames.TryGetValue(code, out var primary) ? primary.DisplayName : null;

        return new ProviderModel
        {
            Npi = item.Npi,
            DisplayName = item.ToDisplayName(),
            EntityType = item.EntityType,
            IsActive = item.IsActive,
            LastName = item.LastName,
            FirstName = item.FirstName,
            MiddleName = item.MiddleName,
            NameSuffix = item.NameSuffix,
            OrganizationName = item.OrganizationName,
            Credential = item.Credential,
            Sex = item.Sex,
            OtherLastName = item.OtherLastName,
            OtherFirstName = item.OtherFirstName,
            OtherNameType = item.OtherNameType,
            PracticeAddressLine1 = item.PracticeAddressLine1,
            PracticeAddressLine2 = item.PracticeAddressLine2,
            PracticeCity = item.PracticeCity,
            PracticeState = item.PracticeState,
            PracticePostalCode = item.PracticePostalCode,
            PracticeCountryCode = item.PracticeCountryCode,
            PracticePhone = item.PracticePhone,
            MailingAddressLine1 = item.MailingAddressLine1,
            MailingAddressLine2 = item.MailingAddressLine2,
            MailingCity = item.MailingCity,
            MailingState = item.MailingState,
            MailingPostalCode = item.MailingPostalCode,
            MailingPhone = item.MailingPhone,
            AuthorizedOfficialFirstName = item.AuthorizedOfficialFirstName,
            AuthorizedOfficialLastName = item.AuthorizedOfficialLastName,
            AuthorizedOfficialTitle = item.AuthorizedOfficialTitle,
            AuthorizedOfficialPhone = item.AuthorizedOfficialPhone,
            PrimaryTaxonomyCode = item.PrimaryTaxonomyCode,
            PrimaryTaxonomy = primaryName,
            Taxonomies = item.ProviderTaxonomyList
                .OrderByDescending(x => x.IsPrimary)
                .ThenBy(x => x.Slot)
                .Select(x => x.ToModel(taxonomyNames))
                .ToList(),
            Training = profile?.ToTrainingModel(currentYear),
            Groups = item.GroupAffiliationList
                .OrderBy(x => x.GroupName, StringComparer.Ordinal)
                .ThenBy(x => x.GroupPacId, StringComparer.Ordinal)
                .ThenBy(x => x.AddressLine1, StringComparer.Ordinal)
                .Select(x => x.ToModel())
                .ToList(),
            Facilities = item.FacilityAffiliationList
                .OrderBy(x => x.FacilityType)
                .ThenBy(x => x.FacilityCcn, StringComparer.Ordinal)
                .Select(x => x.ToModel(facilities))
                .ToList(),
            OffersTelehealth = profile?.OffersTelehealth,
            IsExcluded = item.ExclusionList.Any(x => x.ReinstatementDate == null),
            Exclusions = item.ExclusionList
                .OrderBy(x => x.ReinstatementDate != null)
                .ThenByDescending(x => x.ExclusionDate)
                .ThenBy(x => x.ExclusionTypeCode, StringComparer.Ordinal)
                .Select(x => x.ToModel())
                .ToList(),
            AcceptsMedicareAssignment = profile?.AcceptsMedicareAssignment ?? MedicareAssignmentConstants.Unknown,
            EnumerationDate = item.EnumerationDate.ToLocalDate(),
            LastUpdateDate = item.LastUpdateDate.ToLocalDate(),
            CertificationDate = item.CertificationDate.ToLocalDate(),
            DeactivationDate = item.DeactivationDate.ToLocalDate(),
            ReactivationDate = item.ReactivationDate.ToLocalDate(),
        };
    }

    public static ProviderTaxonomyModel ToModel(this DbEntity.ProviderTaxonomy item, IReadOnlyDictionary<string, TaxonomyNames> taxonomyNames)
    {
        taxonomyNames.TryGetValue(item.TaxonomyCode, out var names);
        return new ProviderTaxonomyModel
        {
            Slot = item.Slot,
            TaxonomyCode = item.TaxonomyCode,
            IsPrimary = item.IsPrimary,
            LicenseNumber = item.LicenseNumber,
            LicenseStateCode = item.LicenseStateCode,
            DisplayName = names?.DisplayName,
            Grouping = names?.Grouping,
            Classification = names?.Classification,
            Specialization = names?.Specialization,
        };
    }

    public static ProviderTrainingModel ToTrainingModel(this DbEntity.ProviderClinicianProfile item, int? currentYear)
    {
        return new ProviderTrainingModel
        {
            MedicalSchool = item.MedicalSchool,
            GraduationYear = item.GraduationYear,
            YearsSinceGraduation = item.GraduationYear is { } year && currentYear is { } now && year <= now ? now - year : null,
            CmsPrimarySpecialty = item.PrimarySpecialty,
            CmsSecondarySpecialties = item.SecondarySpecialties,
        };
    }

    public static ProviderExclusionModel ToModel(this DbEntity.ProviderExclusion item)
    {
        return new ProviderExclusionModel
        {
            ExclusionTypeCode = item.ExclusionTypeCode,
            ExclusionTypeText = ExclusionTypeDisplay.For(item.ExclusionTypeCode),
            ExclusionDate = item.ExclusionDate.ToLocalDate(),
            ReinstatementDate = item.ReinstatementDate.ToLocalDate(),
            WaiverDate = item.WaiverDate.ToLocalDate(),
            WaiverState = item.WaiverState,
            ListedGeneral = item.ListedGeneral,
            ListedSpecialty = item.ListedSpecialty,
            IsCurrent = item.ReinstatementDate is null,
        };
    }

    public static ProviderGroupModel ToModel(this DbEntity.ProviderGroupAffiliation item)
    {
        return new ProviderGroupModel
        {
            GroupPacId = item.GroupPacId,
            GroupName = item.GroupName,
            GroupMemberCount = item.GroupMemberCount,
            AddressLine1 = item.AddressLine1,
            AddressLine2 = item.AddressLine2,
            City = item.City,
            State = item.State,
            PostalCode = item.PostalCode,
            Phone = item.Phone,
            AcceptsMedicareAssignment = item.AcceptsMedicareAssignment,
        };
    }

    public static ProviderFacilityModel ToModel(this DbEntity.ProviderFacilityAffiliation item, IReadOnlyDictionary<string, DbEntity.Facility>? facilities)
    {
        DbEntity.Facility? facility = null;
        facilities?.TryGetValue(item.FacilityCcn, out facility);
        return new ProviderFacilityModel
        {
            FacilityCcn = item.FacilityCcn,
            FacilityType = item.FacilityType,
            ParentCcn = item.ParentCcn,
            FacilityName = facility?.Name,
            City = facility?.City,
            State = facility?.State,
        };
    }

    /// <summary>
    /// The first instant (UTC) of a calendar date. Filter dates are <c>LocalDate</c>, the columns are UTC
    /// timestamps, and Npgsql refuses a <c>DateTime</c> of unspecified kind for a <c>timestamptz</c> parameter.
    /// </summary>
    public static DateTime ToUtcStart(this LocalDate date)
        => DateTime.SpecifyKind(date.ToDateTime(), DateTimeKind.Utc);

    /// <summary>The first instant (UTC) of the day AFTER <paramref name="date"/>: an exclusive upper bound that keeps the whole day.</summary>
    public static DateTime ToUtcEndExclusive(this LocalDate date)
        => date.PlusDays(1).ToUtcStart();

    /// <summary>The detail view's include helper: the taxonomy slots and the CMS enrichment rows (clinician profile, groups, facilities), as a split query so one provider never multiplies rows.</summary>
    public static IQueryable<DbEntity.Provider> WithProviderIncludes(this IQueryable<DbEntity.Provider> source)
        => source
            .Include(x => x.ProviderTaxonomyList)
            .Include(x => x.ClinicianProfile)
            .Include(x => x.GroupAffiliationList)
            .Include(x => x.FacilityAffiliationList)
            .Include(x => x.ExclusionList)
            .AsSplitQuery();

    /// <summary>
    /// The list view's include helper. The list needs no child rows (the primary taxonomy is a column on the
    /// provider), so this is <c>AsNoTracking</c> only. It exists so the two views name their loading in one place.
    /// </summary>
    public static IQueryable<DbEntity.Provider> WithProviderListIncludes(this IQueryable<DbEntity.Provider> source)
        => source.AsNoTracking();
}
