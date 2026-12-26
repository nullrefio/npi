namespace Nullref.NpiData.Domain.Types;

/// <summary>
/// Display text for the OIG exclusion authority codes in the LEIE <c>EXCLTYPE</c> column. A static map, not a database lookup.
/// A code not in the map is shown as the code itself, so a new OIG code never hides an exclusion.
/// </summary>
public static class ExclusionTypeDisplay
{
    private static readonly Dictionary<string, string> Text = new(StringComparer.OrdinalIgnoreCase)
    {
        ["1128a1"] = "1128(a)(1): conviction of program-related crimes",
        ["1128a2"] = "1128(a)(2): conviction relating to patient abuse or neglect",
        ["1128a3"] = "1128(a)(3): felony conviction relating to health care fraud",
        ["1128a4"] = "1128(a)(4): felony conviction relating to a controlled substance",
        ["1128b1"] = "1128(b)(1): misdemeanor conviction relating to health care fraud",
        ["1128b2"] = "1128(b)(2): conviction relating to obstruction of an investigation",
        ["1128b3"] = "1128(b)(3): misdemeanor conviction relating to a controlled substance",
        ["1128b4"] = "1128(b)(4): license revocation, suspension or surrender",
        ["1128b5"] = "1128(b)(5): suspension or exclusion under a federal or state health care program",
        ["1128b6"] = "1128(b)(6): claims for excessive charges or unnecessary services",
        ["1128b7"] = "1128(b)(7): fraud, kickbacks and other prohibited activities",
        ["1128b8"] = "1128(b)(8): entities controlled by a sanctioned individual",
        ["1128b14"] = "1128(b)(14): default on health education loan or scholarship obligations",
        ["1128b15"] = "1128(b)(15): individuals controlling a sanctioned entity",
        ["1128b16"] = "1128(b)(16): making false statements or misrepresentations of material fact",
        ["1156"] = "1156: failure to meet professional obligations",
    };

    /// <summary>The display text for <paramref name="code"/>, or the code itself (trimmed) when it is not in the map.</summary>
    public static string For(string code)
    {
        var key = code.Trim();
        return Text.TryGetValue(key, out var text) ? text : key;
    }

    /// <summary>The short form, for example <c>1128(b)(4)</c>, used in a one line banner. An unknown code is returned as is.</summary>
    public static string Short(string code)
    {
        var text = For(code);
        var colon = text.IndexOf(':');
        return colon > 0 ? text[..colon] : text;
    }
}
