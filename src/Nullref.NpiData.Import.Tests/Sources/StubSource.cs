using Nullref.NpiData.Import.Sources;
using NpgsqlTypes;

namespace Nullref.NpiData.Import.Tests.Sources;

/// <summary>
/// A tiny made-up source for the framework tests: NPI, label (free text, SSN guarded), a date of birth that is in the file but
/// must never be read, a phone, a ZIP that may be absent. It targets the scratch table <c>public.stub_item</c> that the tests create.
/// </summary>
internal sealed class StubSource : ISnapshotImportSource
{
    public const string Npi = "NPI";
    public const string Label = "LABEL";
    public const string Dob = "DOB";
    public const string Phone = "PHONE";
    public const string Zip = "ZIP";
    public const string Since = "SINCE";

    public ImportFileKindConstants Kind => ImportFileKindConstants.OigLeie;

    public string Name => "Stub";

    public char Delimiter { get; init; } = ',';

    public SourceColumns Columns { get; } = new(
        [Npi, Label, Dob, Phone, Zip, Since],
        mapped: [Npi, Label, Phone, Zip, Since],
        optional: [Zip],
        aliases: new Dictionary<string, string> { ["NATIONAL PROVIDER ID"] = Npi },
        npiColumn: Npi);

    public string? DefaultSourceUrl => "https://example.test/stub";

    public IReadOnlyList<StageTable> StageTables { get; } =
    [
        new("stub_item",
        [
            new StageField("npi", NpgsqlDbType.Varchar, 10, NotNull: true),
            new StageField("label", NpgsqlDbType.Varchar, 20),
            new StageField("phone", NpgsqlDbType.Varchar, 10),
            new StageField("zip", NpgsqlDbType.Varchar, 10),
            new StageField("since", NpgsqlDbType.TimestampTz),
        ]),
    ];

    public string? MatchTable => "stub_item";

    /// <summary>Set to make the merge fail after it has deleted the old rows, to prove the transaction rolls back.</summary>
    public bool FailMerge { get; init; }

    public IReadOnlyList<string> MergeStatements => FailMerge
        ?
        [
            "DELETE FROM public.stub_item",
            "INSERT INTO public.stub_item (provider_id, label) SELECT m.provider_id, s.label FROM stage.stub_item s JOIN npi_map m ON m.npi = s.npi",
            "SELECT 1/0",
        ]
        :
        [
            "DELETE FROM public.stub_item",
            "INSERT INTO public.stub_item (provider_id, label) SELECT m.provider_id, s.label FROM stage.stub_item s JOIN npi_map m ON m.npi = s.npi",
        ];

    public int Completed { get; private set; }

    public void MapRow(SourceRow row, IStageSink sink)
    {
        var npi = row.Npi();
        sink.Add("stub_item", npi, row.Text(Label, 20), row.Digits(Phone, 10), row.Code(Zip, 10), row.Date(Since));
    }

    public void Complete(IStageSink sink, SourceStats stats)
    {
        Completed++;
        stats.Count("completed");
    }
}
