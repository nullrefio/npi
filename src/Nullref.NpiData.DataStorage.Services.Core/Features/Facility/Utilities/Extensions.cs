using Nullref.NpiData.DataStorage.Services.Core.Features.Facility.Models;

namespace Nullref.NpiData.DataStorage.Services.Core.Features.Facility.Utilities;

public static class Extensions
{
    public static FacilityListModel ToListModel(this DbEntity.Facility item)
    {
        var model = new FacilityListModel();
        item.CopyTo(model);
        return model;
    }

    public static FacilityModel ToModel(this DbEntity.Facility item, int affiliatedProviderCount)
    {
        var model = new FacilityModel { AffiliatedProviderCount = affiliatedProviderCount };
        item.CopyTo(model);
        return model;
    }

    public static Facility340BModel ToModel(this DbEntity.Facility340BEntity item, DateTime today) =>
        new()
        {
            Entity340BId = item.Entity340BId,
            EntityType = item.EntityType,
            ParticipatingSince = item.ParticipatingSince?.ToLocalDate(),
            TerminatedDate = item.TerminatedDate?.ToLocalDate(),
            IsActive = item.TerminatedDate is null || item.TerminatedDate > today,
            ContractPharmacyCount = item.ContractPharmacyCount,
        };

    /// <summary>
    /// The enrollment with its owners. Owners are ordered so the ownership interests come first, largest percentage first, then by role code and name (a null name last).
    /// <paramref name="enrollmentCounts"/> maps an owner PAC ID to the number of enrollments that list it, this one included.
    /// </summary>
    public static FacilityEnrollmentModel ToModel(this DbEntity.FacilityEnrollment item, IEnumerable<DbEntity.FacilityOwner> owners, IReadOnlyDictionary<string, int> enrollmentCounts, bool hasProviderProfile) =>
        new()
        {
            EnrollmentId = item.EnrollmentId,
            FacilityType = item.FacilityType,
            ProviderType = item.ProviderType,
            Npi = item.Npi,
            HasProviderProfile = hasProviderProfile,
            PacId = item.PacId,
            OrganizationName = item.OrganizationName,
            DoingBusinessAs = item.DoingBusinessAs,
            OrganizationStructure = item.OrganizationStructure,
            EnrollmentState = item.EnrollmentState,
            Owners = owners
                .OrderByDescending(x => x.OwnershipPercent.HasValue)
                .ThenByDescending(x => x.OwnershipPercent)
                .ThenBy(x => x.RoleCode, StringComparer.Ordinal)
                .ThenBy(x => x.OwnerName is null)
                .ThenBy(x => x.OwnerName, StringComparer.Ordinal)
                .ThenBy(x => x.OwnerPacId, StringComparer.Ordinal)
                .Select(x => x.ToModel(enrollmentCounts.TryGetValue(x.OwnerPacId, out var count) ? Math.Max(count - 1, 0) : 0))
                .ToList(),
        };

    private static FacilityOwnerModel ToModel(this DbEntity.FacilityOwner item, int otherEnrollmentCount) =>
        new()
        {
            OwnerPacId = item.OwnerPacId,
            OwnerType = item.OwnerType,
            OwnerName = item.OwnerName,
            OwnerTitle = item.OwnerTitle,
            RoleCode = item.RoleCode,
            Role = item.Role,
            OwnershipPercent = item.OwnershipPercent,
            AssociationDate = item.AssociationDate?.ToLocalDate(),
            IsHoldingCompany = item.IsHoldingCompany,
            IsPrivateEquity = item.IsPrivateEquity,
            IsReit = item.IsReit,
            IsForProfit = item.IsForProfit,
            IsNonProfit = item.IsNonProfit,
            OtherEnrollmentCount = otherEnrollmentCount,
        };

    private static void CopyTo(this DbEntity.Facility item, FacilityListModel model)
    {
        model.Ccn = item.Ccn;
        model.Name = item.Name;
        model.FacilityType = item.FacilityType;
        model.HospitalType = item.HospitalType;
        model.Ownership = item.Ownership;
        model.AddressLine1 = item.AddressLine1;
        model.City = item.City;
        model.State = item.State;
        model.PostalCode = item.PostalCode;
        model.Phone = item.Phone;
        model.OverallStarRating = item.OverallStarRating;
    }
}
