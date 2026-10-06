using Nullref.NpiData.DataStorage.Services.Core.Features.ShortageArea.Models;

namespace Nullref.NpiData.DataStorage.Services.Core.Features.ShortageArea.Utilities;

public static class Extensions
{
    public static ShortageMapLayerConstants ToLayer(this HpsaDisciplineConstants discipline) => discipline switch
    {
        HpsaDisciplineConstants.PrimaryCare => ShortageMapLayerConstants.PrimaryCare,
        HpsaDisciplineConstants.MentalHealth => ShortageMapLayerConstants.MentalHealth,
        HpsaDisciplineConstants.Dental => ShortageMapLayerConstants.Dental,
        _ => ShortageMapLayerConstants.Unknown,
    };

    public static ShortageCountyDesignationModel ToDesignation(this DbEntity.ShortageArea item) => new()
    {
        Layer = item.Discipline.ToLayer(),
        DesignationId = item.HpsaId,
        Name = item.Name,
        DesignationType = item.DesignationType.ToString(),
        Status = item.Status.ToString(),
        Score = item.Score,
        IsRural = item.IsRural,
    };

    public static ShortageCountyDesignationModel ToDesignation(this DbEntity.UnderservedArea item) => new()
    {
        Layer = ShortageMapLayerConstants.MedicallyUnderserved,
        DesignationId = item.MuaId,
        Name = item.Name,
        DesignationType = item.DesignationType.ToString(),
        Status = item.Status,
        Score = item.Score,
        IsRural = item.IsRural,
    };
}
