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
