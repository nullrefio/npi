using Nullref.NpiData.DataStorage.Services.Core.Features.Taxonomy.Models;

namespace Nullref.NpiData.DataStorage.Services.Core.Features.Taxonomy.Utilities;

public static class Extensions
{
    public static TaxonomyListModel ToListModel(this DbEntity.Taxonomy item)
    {
        return new TaxonomyListModel
        {
            Code = item.Code,
            Grouping = item.Grouping,
            Classification = item.Classification,
            Specialization = item.Specialization,
            DisplayName = item.DisplayName,
            Section = item.Section,
        };
    }
}
