namespace Nullref.NpiData.Import.Sources;

/// <summary>
/// NPPES as the first <see cref="IImportSource"/>. It describes the file (kind, delimiter, the 330 column contract) and is what
/// the command line resolves <c>--Source=NppesFull</c> / <c>NppesWeekly</c> to. The import itself stays in <see cref="NppesImporter"/>:
/// NPPES is the spine and merges by <c>source_hash</c> with set-based SQL, not as a snapshot replace, and its behaviour and tests
/// are unchanged. <see cref="NppesHeader"/> and <see cref="NppesColumns"/> remain the single definition of its layout.
/// </summary>
public sealed class NppesSource(ImportFileKindConstants kind) : IImportSource
{
    public static readonly NppesSource Full = new(ImportFileKindConstants.NppesFull);
    public static readonly NppesSource Weekly = new(ImportFileKindConstants.NppesWeekly);

    public ImportFileKindConstants Kind { get; } = kind is ImportFileKindConstants.NppesFull or ImportFileKindConstants.NppesWeekly
        ? kind
        : throw new ArgumentOutOfRangeException(nameof(kind), kind, "NPPES is NppesFull or NppesWeekly.");

    public string Name => Kind.ToString();

    public char Delimiter => ',';

    public SourceColumns Columns { get; } = new(
        NppesColumns.Expected,
        mapped: NppesColumns.Expected,
        aliases: NppesColumns.Aliases,
        npiColumn: NppesColumns.Npi);

    public string? DefaultSourceUrl => "https://download.cms.gov/nppes/NPI_Files.html";
}
