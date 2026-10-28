using NodaTime;
using Nullref.NpiData.DataStorage.Services.Core.Features.Provider.Models;
using Nullref.NpiData.DataStorage.Services.Core.Features.Taxonomy.Services;

namespace Nullref.NpiData.DataStorage.Services.Core.Features.Provider.Utilities;

public static class Extensions
{
    /// <summary>
    /// The Medicare specialty code inside a PPEF provider type code: the part after the hyphen of <c>14-08</c> is <c>08</c>, the code the taxonomy crosswalk uses.
    /// A code without a hyphen is used as it is. (Checked against the crosswalk file's format, not yet against the full PPEF release.)
    /// </summary>
    public static string ToCrosswalkCode(this string providerTypeCode)
    {
        var code = providerTypeCode.Trim();
        var hyphen = code.LastIndexOf('-');
        return hyphen >= 0 ? code[(hyphen + 1)..] : code;
    }

    /// <summary>
    /// "LAST, First Middle Suffix" for a person (NPPES already writes names in capitals), the legal business
    /// name for an organization, and the NPI for the rare row that has neither.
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

    /// <summary>Which addresses an operator-entered suppression hides (see <see cref="DbEntity.ProviderDisplaySuppression"/>).</summary>
    public readonly record struct AddressSuppression(bool Practice, bool Mailing);

    /// <summary>Cuts a ZIP+4 (<c>12345-6789</c> or <c>123456789</c>) to its five digits; anything shorter is returned as is.</summary>
    public static string? ZipFive(string? postalCode)
        => postalCode is { Length: > 5 } ? postalCode[..5] : postalCode;

    /// <summary>
    /// Withholds the street lines (and the ZIP+4) the suppression names. Search is untouched: this runs on the mapped model, after the query.
    /// Idempotent. A suppression that hides nothing leaves the model as it was.
    /// </summary>
    public static void ApplySuppression(this ProviderModel model, AddressSuppression suppression)
    {
        if (suppression.Practice)
        {
            model.PracticeAddressLine1 = null;
            model.PracticeAddressLine2 = null;
            model.PracticePostalCode = ZipFive(model.PracticePostalCode);

            // the secondary practice locations are practice addresses too: a provider who asked for the street address to be withheld is not
            // revealed by a second listing of it
            foreach (var location in model.SecondaryLocations ?? [])
            {
                location.AddressLine1 = null;
                location.AddressLine2 = null;
                location.PostalCode = ZipFive(location.PostalCode);
            }
        }

        if (suppression.Mailing)
        {
            model.MailingAddressLine1 = null;
            model.MailingAddressLine2 = null;
            model.MailingPostalCode = ZipFive(model.MailingPostalCode);
        }

        model.AddressSuppressed = suppression.Practice || suppression.Mailing;
    }

    public static ProviderLocationModel ToModel(this DbEntity.ProviderPracticeLocation item) => new()
    {
        AddressLine1 = item.AddressLine1, AddressLine2 = item.AddressLine2, City = item.City, State = item.State, PostalCode = item.PostalCode, CountryCode = item.CountryCode,
        Phone = item.Phone, PhoneExtension = item.PhoneExtension,
    };

    /// <summary>The list shape carries no street lines, so only the ZIP+4 is cut, and only for a practice suppression.</summary>
    public static void ApplySuppression(this ProviderListModel model, AddressSuppression suppression)
    {
        if (suppression.Practice)
        {
            model.PracticePostalCode = ZipFive(model.PracticePostalCode);
            if (model.MatchedLocation is { } matched)
            {
                matched.AddressLine1 = null;
                matched.AddressLine2 = null;
                matched.PostalCode = ZipFive(matched.PostalCode);
            }
        }

        model.AddressSuppressed = suppression.Practice || suppression.Mailing;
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
        LocalDate? today = null)
    {
        int? currentYear = today?.Year;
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
            Medicare = item.ToMedicareModel(today),
            PracticeActivity = item.ToPracticeActivityModel(),
            IndustryPayments = item.IndustryPaymentList.Count == 0
                ? null
                : item.IndustryPaymentList
                    .OrderBy(x => x.Category)
                    .Select(x => new IndustryPaymentModel
                    {
                        Category = x.Category, ProgramYear = x.ProgramYear, TotalDollars = x.TotalDollars, PaymentCount = x.PaymentCount, TopNatureOfPayment = x.TopNatureOfPayment,
                    })
                    .ToList(),
            SecondaryLocations = item.PracticeLocationList.Count == 0 ? null : item.PracticeLocationList.OrderBy(x => x.Ordinal).Select(x => x.ToModel()).ToList(),
            OtherOrganizationNames = item.OtherNameList.Count == 0
                ? null
                : item.OtherNameList
                    .OrderBy(x => x.NameType)
                    .ThenBy(x => x.Name, StringComparer.OrdinalIgnoreCase)
                    .Select(x => new ProviderOtherNameModel { Name = x.Name, NameType = x.NameType, CreatedDate = x.CreatedDate.ToLocalDate() })
                    .ToList(),
            Endpoints = item.EndpointList.Count == 0
                ? null
                : item.EndpointList
                    .OrderBy(x => x.EndpointType, StringComparer.Ordinal)
                    .ThenBy(x => x.Endpoint, StringComparer.Ordinal)
                    .Select(x => new ProviderEndpointModel
                    {
                        EndpointType = x.EndpointType, EndpointTypeDescription = x.EndpointTypeDescription, Endpoint = x.Endpoint, Description = x.Description, UseCode = x.UseCode,
                        UseDescription = x.UseDescription, IsAffiliated = x.IsAffiliated, AffiliationName = x.AffiliationName,
                    })
                    .ToList(),
            MipsScores = item.MipsScoreList.Count == 0
                ? null
                : item.MipsScoreList
                    .OrderBy(x => x.ReportingSource != "individual")
                    .ThenByDescending(x => x.FinalScore)
                    .ThenBy(x => x.OrgPacId, StringComparer.Ordinal)
                    .Select(x => new MipsScoreModel
                    {
                        PerformanceYear = x.PerformanceYear, ReportingSource = x.ReportingSource, OrgPacId = x.OrgPacId, FinalScore = x.FinalScore, QualityScore = x.QualityScore,
                        PromotingInteroperabilityScore = x.PromotingInteroperabilityScore, ImprovementActivitiesScore = x.ImprovementActivitiesScore, CostScore = x.CostScore,
                    })
                    .ToList(),
            IsExcluded = item.ExclusionList.Any(x => x.ReinstatementDate == null) || item.SamExclusionList.Any(x => x.IsCurrent(today)) || item.StateMedicaidExclusionList.Any(x => x.IsCurrent(today)),
            Exclusions = item.ExclusionList
                .OrderBy(x => x.ReinstatementDate != null)
                .ThenByDescending(x => x.ExclusionDate)
                .ThenBy(x => x.ExclusionTypeCode, StringComparer.Ordinal)
                .Select(x => x.ToModel())
                .ToList(),
            SamExclusions = item.SamExclusionList
                .Select(x => x.ToModel(today))
                .DistinctBy(x => (x.Classification, x.ExclusionProgram, x.ExclusionType, x.ExcludingAgency, x.ActiveDate, x.TerminationDate, x.IsIndefinite))
                .OrderBy(x => !x.IsCurrent)
                .ThenByDescending(x => x.ActiveDate)
                .ThenBy(x => x.ExcludingAgency, StringComparer.Ordinal)
                .ThenBy(x => x.SamNumber, StringComparer.Ordinal)
                .ToList(),
            StateMedicaidExclusions = item.StateMedicaidExclusionList
                .Select(x => x.ToModel(today))
                .OrderBy(x => !x.IsCurrent)
                .ThenBy(x => x.StateCode, StringComparer.Ordinal)
                .ThenByDescending(x => x.EffectiveDate)
                .ThenBy(x => x.ActionText, StringComparer.Ordinal)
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

    /// <summary>The practice activity section, or null when none of the three CMS utilization files has the provider.</summary>
    public static PracticeActivityModel? ToPracticeActivityModel(this DbEntity.Provider item)
    {
        var summary = item.PracticeSummary;
        var partD = item.PartDSummary;
        if (summary is null && partD is null && item.TopServiceList.Count == 0)
        {
            return null;
        }

        var top = item.TopServiceList.OrderBy(x => x.Rank).ToList();
        return new PracticeActivityModel
        {
            Medicare = summary is null
                ? null
                : new PracticeMedicareModel
                {
                    DataYear = summary.DataYear,
                    Beneficiaries = summary.MedicareBeneficiaries,
                    Services = summary.MedicareServices,
                    PaymentDollars = summary.MedicarePaymentDollars,
                },
            TopServicesDataYear = top.Count == 0 ? null : top[0].DataYear,
            TopServices = top
                .Select(x => new PracticeTopServiceModel { Rank = x.Rank, HcpcsCode = x.HcpcsCode, Description = x.Description, Services = x.Services, Beneficiaries = x.Beneficiaries })
                .ToList(),
            PartD = partD is null ? null : new PracticePartDModel { DataYear = partD.DataYear, Claims = partD.Claims, Beneficiaries = partD.Beneficiaries },
        };
    }

    /// <summary>The Medicare section, or null when none of the four CMS files has the provider (no data is not "not enrolled").</summary>
    public static MedicareStatusModel? ToMedicareModel(this DbEntity.Provider item, LocalDate? today)
    {
        if (item.MedicareEnrollmentList.Count == 0 && item.OrderReferring is null && item.OptOutList.Count == 0 && item.OtpEnrollment is null && item.RevocationList.Count == 0
            && item.PendingList.Count == 0 && item.RevalidationDueList.Count == 0)
        {
            return null;
        }

        var optOuts = item.OptOutList
            .Select(x => new MedicareOptOutModel
            {
                EffectiveDate = x.OptOutEffectiveDate.ToLocalDate(),
                EndDate = x.OptOutEndDate.ToLocalDate(),
                Specialty = x.Specialty,
                IsCurrent = today is { } d && x.IsCurrent(d),
            })
            .OrderByDescending(x => x.IsCurrent)
            .ThenByDescending(x => x.EffectiveDate)
            .ToList();
        var order = item.OrderReferring;

        return new MedicareStatusModel
        {
            Enrolled = item.MedicareEnrollmentList.Count > 0,
            EnrollmentStates = item.MedicareEnrollmentList.Select(x => x.EnrollmentState).Where(x => !string.IsNullOrEmpty(x)).Select(x => x!).Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal).ToList(),
            EnrollmentTypes = item.MedicareEnrollmentList.Select(x => x.ProviderTypeDescription).Where(x => !string.IsNullOrEmpty(x)).Select(x => x!).Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal).ToList(),
            CanOrderAndRefer = order is { } o && (o.CanOrderPartB || o.CanOrderDme || o.CanOrderHomeHealth || o.CanOrderPowerMobility || o.CanOrderHospice) ? true : null,
            OrderReferring = order is null
                ? null
                : new MedicareOrderReferringModel
                {
                    PartB = order.CanOrderPartB,
                    Dme = order.CanOrderDme,
                    HomeHealth = order.CanOrderHomeHealth,
                    PowerMobility = order.CanOrderPowerMobility,
                    Hospice = order.CanOrderHospice,
                },
            OptedOut = optOuts.Any(x => x.IsCurrent),
            OptOutUntil = optOuts.FirstOrDefault(x => x.IsCurrent)?.EndDate,
            OptOuts = optOuts,
            OpioidTreatmentProgramSince = item.OtpEnrollment?.EffectiveDate.ToLocalDate(),
            EnrollmentPending = item.PendingList.Count > 0,
            EnrollmentPendingCategories = item.PendingList.Select(x => x.Category).Distinct().Order().ToList(),
            RevalidationDueDate = today is { } now
                ? item.RevalidationDueList.Select(x => x.DueDate.ToLocalDate()).Where(x => x >= now).OrderBy(x => x).Select(x => (LocalDate?)x).FirstOrDefault()
                : null,
            Revoked = item.RevocationList.Count > 0,
            Revocations = item.RevocationList
                .OrderByDescending(x => x.RevocationDate)
                .ThenBy(x => x.ReasonCode, StringComparer.Ordinal)
                .Select(x => new MedicareRevocationModel
                {
                    RevocationDate = x.RevocationDate.ToLocalDate(),
                    ReasonCode = x.ReasonCode,
                    ReasonDescription = x.ReasonDescription,
                    ReenrollmentBarEndDate = x.ReenrollmentBarEndDate.ToLocalDate(),
                })
                .ToList(),
        };
    }

    /// <summary>An opt-out period is in effect on <paramref name="today"/>: it has begun and has not ended (no end date is open-ended).</summary>
    public static bool IsCurrent(this DbEntity.ProviderOptOut item, LocalDate today)
        => item.OptOutEffectiveDate.ToLocalDate() <= today && (item.OptOutEndDate is null || item.OptOutEndDate.ToLocalDate() >= today);

    public static StateLicenseModel ToModel(this DbEntity.StateLicense item, string state, string listedNumber)
    {
        return new StateLicenseModel
        {
            LicenseStateCode = state,
            LicenseNumber = listedNumber,
            Found = true,
            Board = item.Board,
            LicenseType = item.LicenseType,
            Status = item.Status,
            IsCurrent = item.IsCurrent,
            IssueDate = item.IssueDate.ToLocalDate(),
            ExpirationDate = item.ExpirationDate.ToLocalDate(),
            HasPublicDiscipline = item.HasPublicDiscipline,
            DisciplineSummary = item.DisciplineSummary,
        };
    }

    public static ShortageAreaModel ToModel(this DbEntity.ShortageArea item)
    {
        return new ShortageAreaModel
        {
            HpsaId = item.HpsaId,
            Discipline = item.Discipline,
            DesignationType = item.DesignationType,
            Status = item.Status,
            Score = item.Score,
            IsRural = item.IsRural,
            Name = item.Name,
            CountyFips = item.CountyFips,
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

    /// <summary>A SAM entry is current when it has no termination date or the date has not passed. With no <paramref name="today"/> only an open entry counts as current.</summary>
    public static bool IsCurrent(this DbEntity.ProviderSamExclusion item, LocalDate? today)
        => item.TerminationDate is null || (today is { } d && item.TerminationDate.ToLocalDate() >= d);

    /// <summary>A state entry is current when the list states no reinstatement and the fixed term, if any, has not ended. With no <paramref name="today"/> an end date is not held against it.</summary>
    public static bool IsCurrent(this DbEntity.ProviderStateMedicaidExclusion item, LocalDate? today)
        => item.ReinstatementDate is null && (item.EndDate is null || today is null || item.EndDate.ToLocalDate() >= today);

    public static StateMedicaidExclusionModel ToModel(this DbEntity.ProviderStateMedicaidExclusion item, LocalDate? today)
    {
        return new StateMedicaidExclusionModel
        {
            StateCode = item.StateCode,
            ListName = item.ListName,
            ActionText = item.ActionText,
            EffectiveDate = item.EffectiveDate.ToLocalDate(),
            EndDate = item.EndDate.ToLocalDate(),
            ReinstatementDate = item.ReinstatementDate.ToLocalDate(),
            IsCurrent = item.IsCurrent(today),
        };
    }

    public static SamExclusionModel ToModel(this DbEntity.ProviderSamExclusion item, LocalDate? today)
    {
        return new SamExclusionModel
        {
            SamNumber = item.SamNumber,
            Classification = item.Classification,
            ExclusionProgram = item.ExclusionProgram,
            ExclusionType = item.ExclusionType,
            ExcludingAgency = item.ExcludingAgency,
            ActiveDate = item.ActiveDate.ToLocalDate(),
            TerminationDate = item.TerminationDate.ToLocalDate(),
            IsIndefinite = item.IsIndefinite,
            CreatedInSamDate = item.CreatedInSamDate.ToLocalDate(),
            IsCurrent = item.IsCurrent(today),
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
            .Include(x => x.SamExclusionList)
            .Include(x => x.StateMedicaidExclusionList)
            .Include(x => x.MedicareEnrollmentList)
            .Include(x => x.OrderReferring)
            .Include(x => x.OptOutList)
            .Include(x => x.OtpEnrollment)
            .Include(x => x.RevocationList)
            .Include(x => x.PendingList)
            .Include(x => x.RevalidationDueList)
            .Include(x => x.PracticeSummary)
            .Include(x => x.PartDSummary)
            .Include(x => x.TopServiceList)
            .Include(x => x.IndustryPaymentList)
            .Include(x => x.MipsScoreList)
            .Include(x => x.PracticeLocationList)
            .Include(x => x.OtherNameList)
            .Include(x => x.EndpointList)
            .AsSplitQuery();

    /// <summary>
    /// The list view's include helper. The list needs no child rows (the primary taxonomy is a column on the
    /// provider), so this is <c>AsNoTracking</c> only. It exists so the two views name their loading in one place.
    /// </summary>
    public static IQueryable<DbEntity.Provider> WithProviderListIncludes(this IQueryable<DbEntity.Provider> source)
        => source.AsNoTracking();
}
