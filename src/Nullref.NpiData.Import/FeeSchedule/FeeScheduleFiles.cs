using System.Globalization;
using CsvHelper;
using CsvHelper.Configuration;

namespace Nullref.NpiData.Import.FeeSchedule;

/// <summary>One payable row of the CMS relative value file. The description column is never read: for CPT codes it belongs to the AMA.</summary>
public sealed record RvuRow(
    string HcpcsCode, string? Modifier, string Status, decimal WorkRvu, decimal? NonFacilityPeRvu, decimal? FacilityPeRvu, decimal MalpracticeRvu, string? GlobalDays, decimal ConversionFactor);

/// <summary>A locality's three geographic practice cost indices.</summary>
public sealed record GpciRow(string CarrierNumber, string LocalityCode, string State, string Name, decimal Work, decimal PracticeExpense, decimal Malpractice);

public sealed class FeeScheduleFormatException(string message) : Exception(message);

/// <summary>
/// Readers for the CMS Physician Fee Schedule files. The relative value file has a three line header whose column order changes between releases, so
/// the columns that matter are found by their header text and checked, and a file that does not look right stops the run.
/// </summary>
public static class FeeScheduleFiles
{
    /// <summary>The status codes CMS pays under the fee schedule: active, restricted coverage, and injection codes.</summary>
    public static readonly HashSet<string> PayableStatus = new(StringComparer.Ordinal) { "A", "R", "T" };

    private static CsvConfiguration Configuration => new(CultureInfo.InvariantCulture) { HasHeaderRecord = false, BadDataFound = null, MissingFieldFound = null };

    public static (List<RvuRow> Rows, int Skipped, string? Release) ReadRvu(TextReader reader)
    {
        using var csv = new CsvReader(reader, Configuration);
        var rows = new List<RvuRow>();
        Dictionary<string, int>? columns = null;
        var skipped = 0;
        string? release = null;
        while (csv.Read())
        {
            var first = Cell(csv, 0);
            if (columns is null)
            {
                var title = string.Join(' ', Enumerable.Range(0, 4).Select(i => Cell(csv, i)));
                if (title.Contains("RELEASED", StringComparison.OrdinalIgnoreCase))
                {
                    release = Cell(csv, 2).Replace("RELEASED", string.Empty, StringComparison.OrdinalIgnoreCase).Trim();
                }

                if (first.Equals("HCPCS", StringComparison.OrdinalIgnoreCase))
                {
                    columns = HeaderColumns(csv);
                }

                continue;
            }

            if (first.Length == 0)
            {
                continue;
            }

            var status = Cell(csv, columns["status"]);
            if (!PayableStatus.Contains(status))
            {
                skipped++;
                continue;
            }

            var code = first.ToUpperInvariant();
            if (code.Length != 5)
            {
                skipped++;
                continue;
            }

            var modifier = Cell(csv, columns["mod"]);
            var nonFacilityNa = Cell(csv, columns["nonFacilityNa"]).Equals("NA", StringComparison.OrdinalIgnoreCase);
            var facilityNa = Cell(csv, columns["facilityNa"]).Equals("NA", StringComparison.OrdinalIgnoreCase);
            rows.Add(new RvuRow(
                code,
                modifier.Length == 0 ? null : modifier.ToUpperInvariant(),
                status,
                Number(csv, columns["work"]),
                nonFacilityNa ? null : Number(csv, columns["nonFacilityPe"]),
                facilityNa ? null : Number(csv, columns["facilityPe"]),
                Number(csv, columns["malpractice"]),
                Cell(csv, columns["global"]) is { Length: > 0 } g ? g : null,
                Number(csv, columns["conversionFactor"])));
        }

        if (columns is null)
        {
            throw new FeeScheduleFormatException("The relative value file has no HCPCS header line.");
        }

        return (rows, skipped, release);
    }

    private static Dictionary<string, int> HeaderColumns(CsvReader csv)
    {
        var header = Enumerable.Range(0, csv.Parser.Count).Select(i => Cell(csv, i).ToUpperInvariant()).ToList();
        int Find(string name)
        {
            var i = header.IndexOf(name);
            return i >= 0 ? i : throw new FeeScheduleFormatException($"The relative value file has no '{name}' column in its header line.");
        }

        var columns = new Dictionary<string, int>
        {
            ["mod"] = Find("MOD"),
            ["status"] = 3,
            ["work"] = 5,
            ["nonFacilityPe"] = 6,
            ["nonFacilityNa"] = 7,
            ["facilityPe"] = 8,
            ["facilityNa"] = 9,
            ["malpractice"] = 10,
            ["global"] = Find("DAYS"),
            ["conversionFactor"] = Find("FACTOR"),
        };

        // The first columns have not moved in any release, but a file that shifted them would produce wrong payments without any error.
        var expected = new Dictionary<int, string> { [3] = "CODE", [5] = "RVU", [6] = "PE RVU", [7] = "INDICATOR", [8] = "PE RVU", [9] = "INDICATOR", [10] = "RVU" };
        foreach (var (i, text) in expected)
        {
            if (header.ElementAtOrDefault(i) != text)
            {
                throw new FeeScheduleFormatException($"The relative value file's column {i + 1} is '{header.ElementAtOrDefault(i)}', expected '{text}': the layout changed.");
            }
        }

        return columns;
    }

    /// <summary>
    /// The GPCI file. The work index is the one <b>with</b> the 1.0 floor (the one Medicare pays with while the floor is law); the file has either
    /// the two work columns (some releases) or only the one with the floor.
    /// </summary>
    public static List<GpciRow> ReadGpci(TextReader reader)
    {
        using var csv = new CsvReader(reader, Configuration);
        var rows = new List<GpciRow>();
        int work = -1, pe = -1, mp = -1;
        while (csv.Read())
        {
            if (work < 0)
            {
                var header = Enumerable.Range(0, csv.Parser.Count).Select(i => Cell(csv, i).ToUpperInvariant()).ToList();
                if (!header.Any(x => x.Contains("LOCALITY NUMBER", StringComparison.Ordinal)))
                {
                    continue;
                }

                work = header.FindIndex(x => x.Contains("PW GPCI", StringComparison.Ordinal) && x.Contains("WITH 1.0 FLOOR", StringComparison.Ordinal) && !x.Contains("WITHOUT", StringComparison.Ordinal));
                pe = header.FindIndex(x => x.Contains("PE GPCI", StringComparison.Ordinal));
                mp = header.FindIndex(x => x.Contains("MP GPCI", StringComparison.Ordinal));
                if (work < 0 || pe < 0 || mp < 0)
                {
                    throw new FeeScheduleFormatException("The GPCI file needs the 'PW GPCI (with 1.0 Floor)', 'PE GPCI' and 'MP GPCI' columns.");
                }

                continue;
            }

            var carrier = Cell(csv, 0);
            var code = Cell(csv, 2);
            if (carrier.Length == 0 || code.Length == 0 || !carrier.All(char.IsAsciiDigit))
            {
                continue;
            }

            rows.Add(new GpciRow(carrier.PadLeft(5, '0'), code.PadLeft(2, '0'), Cell(csv, 1).ToUpperInvariant(), Cell(csv, 3).TrimEnd('*', ' '), Number(csv, work), Number(csv, pe), Number(csv, mp)));
        }

        if (work < 0)
        {
            throw new FeeScheduleFormatException("The GPCI file has no 'Locality Number' header line.");
        }

        return rows;
    }

    private static string Cell(CsvReader csv, int index) => (csv.TryGetField(index, out string? v) ? v : null)?.Trim() ?? string.Empty;

    private static decimal Number(CsvReader csv, int index) =>
        decimal.TryParse(Cell(csv, index), NumberStyles.Number, CultureInfo.InvariantCulture, out var value)
            ? value
            : throw new FeeScheduleFormatException($"Row {csv.Parser.Row}: '{Cell(csv, index)}' is not a number (column {index + 1}).");
}

/// <summary>The fee schedule payment formula.</summary>
public static class FeeScheduleCalculator
{
    /// <summary><c>[(work x PW) + (PE RVU x PE GPCI) + (malpractice x MP)] x conversion factor</c>, rounded half away from zero to the cent, as CMS does.</summary>
    public static decimal? Amount(decimal work, decimal? practiceExpense, decimal malpractice, GpciRow gpci, decimal conversionFactor) =>
        practiceExpense is null
            ? null
            : Math.Round(((work * gpci.Work) + (practiceExpense.Value * gpci.PracticeExpense) + (malpractice * gpci.Malpractice)) * conversionFactor, 2, MidpointRounding.AwayFromZero);
}
