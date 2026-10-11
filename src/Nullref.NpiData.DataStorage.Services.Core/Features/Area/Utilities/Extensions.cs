using Nullref.NpiData.DataStorage.Services.Core.Features.Area.Models;

namespace Nullref.NpiData.DataStorage.Services.Core.Features.Area.Utilities;

public static class Extensions
{
    public static AreaDemographicsModel ToModel(this DbEntity.AreaDemographics item) => new()
    {
        SurveyYear = item.SurveyYear,
        Population = item.Population,
        MedianAge = item.MedianAge,
        Percent65Plus = item.Percent65Plus,
        MedianHouseholdIncome = item.MedianHouseholdIncome,
        PercentUninsured = item.PercentUninsured,
        PercentWithDisability = item.PercentWithDisability,
        PercentNonEnglishAtHome = item.PercentNonEnglishAtHome,
    };

    public static AreaWageModel ToModel(this DbEntity.OccupationWage item) => new()
    {
        SocCode = item.SocCode,
        OccupationTitle = item.OccupationTitle ?? item.SocCode,
        AreaName = item.AreaName,
        Year = item.Year,
        Employment = item.Employment,
        HourlyMedian = item.HourlyMedian,
        AnnualP10 = item.AnnualP10,
        AnnualP25 = item.AnnualP25,
        AnnualMedian = item.AnnualMedian,
        AnnualP75 = item.AnnualP75,
        AnnualP90 = item.AnnualP90,
    };
}
