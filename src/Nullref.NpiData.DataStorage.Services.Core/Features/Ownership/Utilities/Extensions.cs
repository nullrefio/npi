using Nullref.NpiData.DataStorage.Services.Core.Features.MapPoint.Models;
using Nullref.NpiData.DataStorage.Services.Core.Features.Ownership.Models;

namespace Nullref.NpiData.DataStorage.Services.Core.Features.Ownership.Utilities;

public static class Extensions
{
    internal static OwnerListModel ToListModel(this OwnerRow item) => new()
    {
        OwnerPacId = item.OwnerPacId,
        Name = item.Name,
        FacilityCount = item.FacilityCount,
        IsPrivateEquity = item.IsPrivateEquity,
        IsHoldingCompany = item.IsHoldingCompany,
        IsReit = item.IsReit,
        IsForProfit = item.IsForProfit,
        IsNonProfit = item.IsNonProfit,
    };

    internal static OwnerFacilityModel ToModel(this DbEntity.FacilityOwner owner, DbEntity.FacilityEnrollment enrollment) => new()
    {
        EnrollmentId = enrollment.EnrollmentId,
        Ccn = enrollment.Ccn,
        Npi = enrollment.Npi,
        Name = enrollment.OrganizationName,
        FacilityType = enrollment.FacilityType,
        State = enrollment.EnrollmentState,
        RoleCode = owner.RoleCode,
        Role = owner.Role,
        IsFinancialInterest = OwnershipRoles.IsFinancialInterest(owner.RoleCode),
        OwnershipPercent = owner.OwnershipPercent,
        AssociationDate = owner.AssociationDate?.ToLocalDate(),
    };

    /// <summary>The flag as CMS published it across rows: true when any says yes, false when some answered and none says yes, null when none answered.</summary>
    internal static bool? Published(this IEnumerable<bool?> values)
    {
        var list = values.ToList();
        return list.Any(x => x == true) ? true : list.Any(x => x == false) ? false : null;
    }
}
