using NpgsqlTypes;

namespace Nullref.NpiData.Import.Sources;

/// <summary>
/// CMS list of revoked Medicare providers. Replaces <c>provider_revocation</c> as a snapshot. Plan step E4.0 says to confirm this file's
/// fields in the profile: until that is done the column names below are a <b>best guess with aliases</b>, only the NPI is required, and
/// every other mapped field is optional (null when the file does not have it, never invented). Names and addresses are never mapped.
/// </summary>
public sealed class CmsRevokedSource : ISnapshotImportSource
{
    public const string Npi = "NPI";
    public const string RevocationDate = "Revocation Effective Date";
    public const string ReasonCode = "Revocation Reason Code";
    public const string ReasonDescription = "Revocation Reason";
    public const string BarEndDate = "Reenrollment Bar Expiration Date";

    public static readonly CmsRevokedSource Instance = new();

    public ImportFileKindConstants Kind => ImportFileKindConstants.CmsRevoked;

    public string Name => nameof(ImportFileKindConstants.CmsRevoked);

    public char Delimiter => ',';

    public string? DefaultSourceUrl => "https://data.cms.gov/provider-characteristics/medicare-provider-supplier-enrollment";

    public SourceColumns Columns { get; } = new(
        [Npi, RevocationDate, ReasonCode, ReasonDescription, BarEndDate],
        mapped: [Npi, RevocationDate, ReasonCode, ReasonDescription, BarEndDate],
        optional: [RevocationDate, ReasonCode, ReasonDescription, BarEndDate],
        aliases: new Dictionary<string, string>
        {
            ["Revocation Date"] = RevocationDate,
            ["Revocation_Effective_Date"] = RevocationDate,
            ["Reason Code"] = ReasonCode,
            ["Revocation_Reason_Code"] = ReasonCode,
            ["Reason"] = ReasonDescription,
            ["Reason Description"] = ReasonDescription,
            ["Revocation_Reason"] = ReasonDescription,
            ["Reenrollment Bar End Date"] = BarEndDate,
            ["Re-enrollment Bar Expiration Date"] = BarEndDate,
            ["Reenrollment_Bar_Expiration_Date"] = BarEndDate,
        },
        npiColumn: Npi,
        allowUnknown: true);

    public IReadOnlyList<StageTable> StageTables { get; } =
    [
        new("revocation_row",
        [
            new StageField("npi", NpgsqlDbType.Varchar, 10, NotNull: true),
            new StageField("revocation_date", NpgsqlDbType.TimestampTz),
            new StageField("reason_code", NpgsqlDbType.Varchar, 20),
            new StageField("reason_description", NpgsqlDbType.Varchar, 200),
            new StageField("bar_end_date", NpgsqlDbType.TimestampTz),
        ]),
    ];

    public string? MatchTable => "revocation_row";

    public IReadOnlyList<string> MergeStatements { get; } = EmbeddedSql.Statements("cms-revoked.sql");

    public void MapRow(SourceRow row, IStageSink sink)
    {
        var npi = row.Npi();
        sink.Add("revocation_row", npi, row.Date(RevocationDate), row.Code(ReasonCode, 20), row.Text(ReasonDescription, 200), row.Date(BarEndDate));
    }

    public void Complete(IStageSink sink, SourceStats stats)
    {
    }
}
