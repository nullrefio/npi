using Nullref.NpiData.DataStorage.Services.Core.Features.MedicalEquipmentSupplier.Models;

namespace Nullref.NpiData.DataStorage.Services.Core.Features.MedicalEquipmentSupplier.Utilities;

public static class Extensions
{
    public static MedicalEquipmentSupplierListModel ToListModel(this DbEntity.MedicalEquipmentSupplier item)
    {
        var model = new MedicalEquipmentSupplierListModel();
        item.CopyTo(model);
        return model;
    }

    public static MedicalEquipmentSupplierModel ToModel(this DbEntity.MedicalEquipmentSupplier item, IEnumerable<string> categories)
    {
        var model = new MedicalEquipmentSupplierModel { Categories = categories.Order(StringComparer.Ordinal).ToList() };
        item.CopyTo(model);
        return model;
    }

    private static void CopyTo(this DbEntity.MedicalEquipmentSupplier item, MedicalEquipmentSupplierListModel model)
    {
        model.SupplierId = item.SupplierId;
        model.BusinessName = item.BusinessName;
        model.PracticeName = item.PracticeName;
        model.AddressLine1 = item.AddressLine1;
        model.City = item.City;
        model.State = item.State;
        model.Zip5 = item.Zip5;
        model.Phone = item.Phone;
        model.AcceptsAssignment = item.AcceptsAssignment;
        model.ParticipationBeginDate = item.ParticipationBeginDate?.ToLocalDate();
        model.Specialties = item.Specialties;
        model.Latitude = item.Latitude;
        model.Longitude = item.Longitude;
    }
}
