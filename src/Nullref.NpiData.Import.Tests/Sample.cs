using Nullref.NpiData.Import;

namespace Nullref.NpiData.Import.Tests;

/// <summary>The synthetic sample file (real header, 20 hand-made rows) and helpers to read it.</summary>
internal static class Sample
{
    public static string Path { get; } = System.IO.Path.Combine(AppContext.BaseDirectory, "Samples", "nppes-sample.csv");

    public static NppesHeader Header() => NppesFileReader.ReadHeader(Path);

    /// <summary>Maps every row; a rejected row becomes <c>null</c> in its place. Index 0 is data row 1.</summary>
    public static List<(NppesProvider? Provider, RowRejectedException? Rejection)> MapAll()
    {
        var mapper = new NppesRowMapper(Header());
        var list = new List<(NppesProvider?, RowRejectedException?)>();
        foreach (var record in NppesFileReader.Read(Path))
        {
            try
            {
                list.Add((mapper.Map(record.Fields), null));
            }
            catch (RowRejectedException ex)
            {
                list.Add((null, ex));
            }
        }

        return list;
    }

    public static NppesProvider Row(string npi) => MapAll().Select(x => x.Provider).First(x => x?.Npi == npi)!;
}
