using Nullref.NpiData.DataStorage.Services.Core.Features.ImportRun.Models;

namespace Nullref.NpiData.DataStorage.Services.Core.Features.ImportRun.Utilities;

public static class Extensions
{
    public static ImportRunListModel ToListModel(this DbEntity.ImportRun item)
    {
        var model = new ImportRunListModel();
        item.Fill(model);
        return model;
    }

    public static ImportRunModel ToModel(this DbEntity.ImportRun item)
    {
        var model = new ImportRunModel
        {
            Errors = item.ImportRunErrorList
                .OrderBy(x => x.RowNumber)
                .Select(x => new ImportRunErrorModel { RowNumber = x.RowNumber, Npi = x.Npi, Message = x.Message })
                .ToList(),
        };
        item.Fill(model);
        return model;
    }

    private static void Fill(this DbEntity.ImportRun item, ImportRunListModel model)
    {
        model.ImportRunId = item.Id;
        model.FileName = item.FileName;
        model.FileKind = item.FileKind;
        model.FileSizeBytes = item.FileSizeBytes;
        model.StartedTimestamp = item.StartedTimestamp.ToLocalDateTime();
        model.FinishedTimestamp = item.FinishedTimestamp?.ToLocalDateTime();
        model.Status = item.Status;
        model.RowsRead = item.RowsRead;
        model.Inserted = item.Inserted;
        model.Updated = item.Updated;
        model.Unchanged = item.Unchanged;
        model.Rejected = item.Rejected;
        model.TotalProviders = item.TotalProviders;
        model.IndividualCount = item.IndividualCount;
        model.OrganizationCount = item.OrganizationCount;
        model.Unmatched = item.Unmatched;
        model.SourceAsOfDate = item.SourceAsOfDate?.ToLocalDate();
        model.SourceDataYear = item.SourceDataYear;
        model.SourceUrl = item.SourceUrl;
        model.Message = item.Message is { Length: > ModelMaxLengthValues.ImportRunMessage } m ? m[..ModelMaxLengthValues.ImportRunMessage] : item.Message;
    }
}
