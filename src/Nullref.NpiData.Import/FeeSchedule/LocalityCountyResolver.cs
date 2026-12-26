using System.Globalization;
using CsvHelper;
using CsvHelper.Configuration;

namespace Nullref.NpiData.Import.FeeSchedule;

/// <summary>One locality line of the CMS "counties included in localities" file.</summary>
public sealed record LocalityLine(string CarrierNumber, string LocalityCode, string State, string Area, string Counties);

/// <summary>A locality with the counties it resolves to.</summary>
public sealed record LocalityCounty(string CarrierNumber, string LocalityCode, string CountyFips);

public sealed record LocalityCountyResult(IReadOnlyList<LocalityCounty> Counties, IReadOnlyList<string> Unresolved, int Conflicts);

/// <summary>
/// Turns the CMS locality crosswalk (<c>26LOCCO.csv</c>) into county FIPS codes. The file names counties as free text: "ALL COUNTIES", "ALL OTHER
/// COUNTIES" (the rest of the state), lists with commas and "AND", suburbs of another state ("... IN VIRGINIA; ... IN MARYLAND"), "ALL COUNTIES,
/// EXCEPT ..." and a few misspellings. A name that does not resolve is returned in <see cref="LocalityCountyResult.Unresolved"/> and is never guessed.
/// A county that two lines claim keeps the first explicit claim and is counted as a conflict.
/// </summary>
public static class LocalityCountyResolver
{
    private static readonly Dictionary<string, string> StateByName = new(StringComparer.Ordinal)
    {
        ["ALABAMA"] = "AL", ["ALASKA"] = "AK", ["ARIZONA"] = "AZ", ["ARKANSAS"] = "AR", ["CALIFORNIA"] = "CA", ["COLORADO"] = "CO",
        ["CONNECTICUT"] = "CT", ["DELAWARE"] = "DE", ["DISTRICT OF COLUMBIA"] = "DC", ["FLORIDA"] = "FL", ["GEORGIA"] = "GA", ["HAWAII"] = "HI",
        ["HAWAII/GUAM"] = "HI", ["IDAHO"] = "ID", ["ILLINOIS"] = "IL", ["INDIANA"] = "IN", ["IOWA"] = "IA", ["KANSAS"] = "KS", ["KENTUCKY"] = "KY",
        ["LOUISIANA"] = "LA", ["MAINE"] = "ME", ["MARYLAND"] = "MD", ["MASSACHUSETTS"] = "MA", ["MICHIGAN"] = "MI", ["MINNESOTA"] = "MN",
        ["MISSISSIPPI"] = "MS", ["MISSOURI"] = "MO", ["MONTANA"] = "MT", ["NEBRASKA"] = "NE", ["NEVADA"] = "NV", ["NEW HAMPSHIRE"] = "NH",
        ["NEW JERSEY"] = "NJ", ["NEW MEXICO"] = "NM", ["NEW YORK"] = "NY", ["NORTH CAROLINA"] = "NC", ["NORTH DAKOTA"] = "ND", ["OHIO"] = "OH",
        ["OKLAHOMA"] = "OK", ["OREGON"] = "OR", ["PENNSYLVANIA"] = "PA", ["PUERTO RICO"] = "PR", ["RHODE ISLAND"] = "RI", ["SOUTH CAROLINA"] = "SC",
        ["SOUTH DAKOTA"] = "SD", ["TENNESSEE"] = "TN", ["TEXAS"] = "TX", ["UTAH"] = "UT", ["VERMONT"] = "VT", ["VIRGINIA"] = "VA",
        ["VIRGIN ISLANDS"] = "VI", ["WASHINGTON"] = "WA", ["WEST VIRGINIA"] = "WV", ["WISCONSIN"] = "WI", ["WYOMING"] = "WY",
    };

    // Spellings in the CMS file that differ from the Census name. Kept small and explicit; anything else that does not match is reported.
    private static readonly Dictionary<string, string> Respelled = new(StringComparer.Ordinal)
    {
        ["ORAGNGE"] = "ORANGE",
        ["DADE"] = "MIAMIDADE",
    };

    /// <summary>Reads the locality file. The state column is blank after its first line in a state, so it is carried forward; footnotes and blank lines are skipped.</summary>
    public static IReadOnlyList<LocalityLine> ReadLines(TextReader reader)
    {
        using var csv = new CsvReader(reader, new CsvConfiguration(CultureInfo.InvariantCulture) { HasHeaderRecord = false, BadDataFound = null, MissingFieldFound = null });
        var lines = new List<LocalityLine>();
        var headerSeen = false;
        var state = string.Empty;
        while (csv.Read())
        {
            var cell = (int i) => (csv.TryGetField(i, out string? v) ? v : null)?.Trim() ?? string.Empty;
            if (!headerSeen)
            {
                headerSeen = cell(1).StartsWith("Locality", StringComparison.OrdinalIgnoreCase);
                continue;
            }

            var carrier = cell(0);
            var code = cell(1);
            if (carrier.Length == 0 || code.Length == 0 || !carrier.All(char.IsAsciiDigit) || !code.All(char.IsAsciiDigit))
            {
                continue;
            }

            if (cell(2).Length > 0)
            {
                state = cell(2).ToUpperInvariant();
            }

            lines.Add(new LocalityLine(carrier.PadLeft(5, '0'), code.PadLeft(2, '0'), state, cell(3).TrimEnd('*', ' '), cell(4)));
        }

        if (!headerSeen)
        {
            throw new FormatException("The locality file has no 'Locality Number' header line.");
        }

        return lines;
    }

    public static LocalityCountyResult Resolve(IReadOnlyList<LocalityLine> lines, IReadOnlyList<CountyRef> counties)
    {
        var byStateKey = counties.GroupBy(x => (x.State, x.Key)).ToDictionary(g => g.Key, g => g.First());
        var inState = counties.GroupBy(x => x.State).ToDictionary(g => g.Key, g => g.ToList());

        var unresolved = new List<string>();
        var claimed = new Dictionary<string, (string Carrier, string Locality)>(StringComparer.Ordinal);
        var result = new List<LocalityCounty>();
        var conflicts = 0;
        var seenLocalities = new HashSet<(string, string)>();

        // The same locality listed twice (Missouri's "rest of state", serviced by two carriers) is one locality.
        var distinct = lines.Where(x => seenLocalities.Add((x.CarrierNumber, x.LocalityCode))).ToList();

        // Pass 1: counties named one by one.
        var wholeState = new List<(LocalityLine Line, string State, HashSet<string> Except, bool Others)>();
        foreach (var line in distinct)
        {
            var rowState = StateByName.GetValueOrDefault(line.State.Trim().ToUpperInvariant(), string.Empty);
            if (rowState.Length == 0)
            {
                unresolved.Add($"{line.CarrierNumber}/{line.LocalityCode}: unknown state '{line.State}'");
                continue;
            }

            foreach (var segment in line.Counties.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            {
                var (text, state) = SplitState(segment, rowState);
                var except = new HashSet<string>(StringComparer.Ordinal);
                var exceptAt = text.IndexOf(", EXCEPT ", StringComparison.OrdinalIgnoreCase);
                var exceptWithoutComma = text.IndexOf(" EXCEPT ", StringComparison.OrdinalIgnoreCase);
                string head = text;
                string? tail = null;
                if (exceptAt >= 0)
                {
                    head = text[..exceptAt];
                    tail = text[(exceptAt + ", EXCEPT ".Length)..];
                }
                else if (exceptWithoutComma >= 0)
                {
                    head = text[..exceptWithoutComma];
                    tail = text[(exceptWithoutComma + " EXCEPT ".Length)..];
                }

                var headKey = CountyDirectory.Normalize(head);
                if (headKey is "ALLCOUNTIES" or "ALLCOUNTYEQUIVALENTS" or "ALLOTHERCOUNTIES")
                {
                    if (tail is not null && headKey != "ALLOTHERCOUNTIES")
                    {
                        foreach (var name in Names(tail))
                        {
                            if (Find(name, state) is { } found)
                            {
                                except.Add(found.Fips);
                            }
                            else
                            {
                                unresolved.Add($"{line.CarrierNumber}/{line.LocalityCode}: '{name}' ({state})");
                            }
                        }
                    }

                    wholeState.Add((line, state, except, headKey == "ALLOTHERCOUNTIES"));
                    continue;
                }

                foreach (var name in Names(text))
                {
                    var found = Find(name, state);
                    if (found is null)
                    {
                        unresolved.Add($"{line.CarrierNumber}/{line.LocalityCode}: '{name}' ({state})");
                        continue;
                    }

                    if (claimed.TryGetValue(found.Fips, out var owner) && owner != (line.CarrierNumber, line.LocalityCode))
                    {
                        conflicts++;
                        continue;
                    }

                    if (claimed.TryAdd(found.Fips, (line.CarrierNumber, line.LocalityCode)))
                    {
                        result.Add(new LocalityCounty(line.CarrierNumber, line.LocalityCode, found.Fips));
                    }
                }
            }
        }

        // Pass 2: whole-state lines take the state's counties nobody named.
        foreach (var (line, state, except, _) in wholeState)
        {
            if (!inState.TryGetValue(state, out var all))
            {
                unresolved.Add($"{line.CarrierNumber}/{line.LocalityCode}: no county list for {state}");
                continue;
            }

            foreach (var county in all)
            {
                if (except.Contains(county.Fips) || claimed.ContainsKey(county.Fips))
                {
                    continue;
                }

                claimed[county.Fips] = (line.CarrierNumber, line.LocalityCode);
                result.Add(new LocalityCounty(line.CarrierNumber, line.LocalityCode, county.Fips));
            }
        }

        return new LocalityCountyResult(result, unresolved, conflicts);

        CountyRef? Find(string name, string state)
        {
            var key = CountyDirectory.Normalize(name);
            return byStateKey.GetValueOrDefault((state, Respelled.GetValueOrDefault(key, key)));
        }
    }

    /// <summary>"ALEXANDRIA CITY, ARLINGTON IN VIRGINIA" gives the names and VA; a segment with no "IN state" keeps the line's state.</summary>
    private static (string Text, string State) SplitState(string segment, string defaultState)
    {
        var at = segment.LastIndexOf(" IN ", StringComparison.OrdinalIgnoreCase);
        if (at > 0 && StateByName.TryGetValue(segment[(at + 4)..].Trim().ToUpperInvariant(), out var state))
        {
            return (segment[..at].Trim(), state);
        }

        // "DISTRICT OF COLUMBIA" in the Washington suburbs line is the county of that name.
        if (StateByName.TryGetValue(segment.Trim().ToUpperInvariant(), out var whole) && whole == "DC")
        {
            return ("DISTRICT OF COLUMBIA", "DC");
        }

        return (segment.Trim(), defaultState);
    }

    /// <summary>Splits a county list on commas, slashes and "AND", dropping the "CNTY" / "COUNTY" / "COUNTIES" words.</summary>
    private static IEnumerable<string> Names(string text)
    {
        var cleaned = text.ToUpperInvariant().Replace(" CNTY", string.Empty, StringComparison.Ordinal).Replace(" COUNTY", string.Empty, StringComparison.Ordinal);
        foreach (var piece in cleaned.Split([',', '/'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            foreach (var part in SplitAnd(piece))
            {
                var name = part.Trim();
                if (name.StartsWith("AND ", StringComparison.Ordinal))
                {
                    name = name[4..].Trim();
                }

                if (name.Length > 0)
                {
                    yield return name;
                }
            }
        }
    }

    private static IEnumerable<string> SplitAnd(string piece) =>
        piece.Split(" AND ", StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
}
