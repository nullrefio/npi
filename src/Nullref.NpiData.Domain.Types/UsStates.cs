namespace Nullref.NpiData.Domain.Types;

/// <summary>The states, the District of Columbia and the territories NPPES uses, with the two-digit FIPS code the first two digits of a county code carry (plan W9). One list for the landing pages, the sitemap and the state supply rate.</summary>
public static class UsStates
{
    public sealed record State(string Code, string Name, string Fips);

    public static IReadOnlyList<State> All { get; } =
    [
        new("AL", "Alabama", "01"), new("AK", "Alaska", "02"), new("AZ", "Arizona", "04"), new("AR", "Arkansas", "05"), new("CA", "California", "06"),
        new("CO", "Colorado", "08"), new("CT", "Connecticut", "09"), new("DE", "Delaware", "10"), new("DC", "District of Columbia", "11"), new("FL", "Florida", "12"),
        new("GA", "Georgia", "13"), new("HI", "Hawaii", "15"), new("ID", "Idaho", "16"), new("IL", "Illinois", "17"), new("IN", "Indiana", "18"),
        new("IA", "Iowa", "19"), new("KS", "Kansas", "20"), new("KY", "Kentucky", "21"), new("LA", "Louisiana", "22"), new("ME", "Maine", "23"),
        new("MD", "Maryland", "24"), new("MA", "Massachusetts", "25"), new("MI", "Michigan", "26"), new("MN", "Minnesota", "27"), new("MS", "Mississippi", "28"),
        new("MO", "Missouri", "29"), new("MT", "Montana", "30"), new("NE", "Nebraska", "31"), new("NV", "Nevada", "32"), new("NH", "New Hampshire", "33"),
        new("NJ", "New Jersey", "34"), new("NM", "New Mexico", "35"), new("NY", "New York", "36"), new("NC", "North Carolina", "37"), new("ND", "North Dakota", "38"),
        new("OH", "Ohio", "39"), new("OK", "Oklahoma", "40"), new("OR", "Oregon", "41"), new("PA", "Pennsylvania", "42"), new("RI", "Rhode Island", "44"),
        new("SC", "South Carolina", "45"), new("SD", "South Dakota", "46"), new("TN", "Tennessee", "47"), new("TX", "Texas", "48"), new("UT", "Utah", "49"),
        new("VT", "Vermont", "50"), new("VA", "Virginia", "51"), new("WA", "Washington", "53"), new("WV", "West Virginia", "54"), new("WI", "Wisconsin", "55"),
        new("WY", "Wyoming", "56"), new("AS", "American Samoa", "60"), new("GU", "Guam", "66"), new("MP", "Northern Mariana Islands", "69"),
        new("PR", "Puerto Rico", "72"), new("VI", "U.S. Virgin Islands", "78"),
    ];

    private static readonly Dictionary<string, State> ByCode = All.ToDictionary(x => x.Code, StringComparer.OrdinalIgnoreCase);

    /// <summary>The state with this two-letter code (any case), or <c>null</c>.</summary>
    public static State? Find(string? code) => code is not null && ByCode.TryGetValue(code.Trim(), out var state) ? state : null;
}
