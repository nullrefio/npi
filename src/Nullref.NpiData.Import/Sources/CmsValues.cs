using System.Globalization;

namespace Nullref.NpiData.Import.Sources;

/// <summary>Value rules shared by the CMS sources.</summary>
internal static class CmsValues
{
    /// <summary>
    /// CMS <c>Y</c> / <c>M</c>. Anything else (blank, <c>N</c>, a new code) is <see cref="MedicareAssignmentConstants.Unknown"/>: not
    /// published is never read as a "no" (plan principle 5). A non-blank value that is not <c>Y</c>/<c>M</c> is counted.
    /// </summary>
    public static MedicareAssignmentConstants Assignment(string? value, SourceStats stats, string counter)
    {
        switch (value?.Trim().ToUpperInvariant())
        {
            case null or "":
                return MedicareAssignmentConstants.Unknown;
            case "Y":
                return MedicareAssignmentConstants.Yes;
            case "M":
                return MedicareAssignmentConstants.Maybe;
            default:
                stats.Count($"{counter}_other_value:{value!.Trim().ToUpperInvariant()[..Math.Min(value.Trim().Length, 8)]}");
                return MedicareAssignmentConstants.Unknown;
        }
    }

    /// <summary>The facility type from CMS's free text (<c>Hospital</c>, <c>Long-term care hospital</c>, ...). Order matters: a long-term care hospital is also a hospital.</summary>
    public static FacilityTypeConstants FacilityType(string? text)
    {
        var t = text?.Trim().ToLowerInvariant();
        if (string.IsNullOrEmpty(t))
        {
            return FacilityTypeConstants.Unknown;
        }

        if (t.Contains("long") && t.Contains("term")) return FacilityTypeConstants.LongTermCare;
        if (t.Contains("rehab")) return FacilityTypeConstants.InpatientRehab;
        if (t.Contains("hospice")) return FacilityTypeConstants.Hospice;
        if (t.Contains("home health")) return FacilityTypeConstants.HomeHealth;
        if (t.Contains("dialysis")) return FacilityTypeConstants.Dialysis;
        if (t.Contains("nursing")) return FacilityTypeConstants.SkilledNursing;
        if (t.Contains("hospital")) return FacilityTypeConstants.Hospital;
        return FacilityTypeConstants.Other;
    }

    /// <summary>A whole number, or null for anything else (blank, "Not Available", "&lt;11"). Never rejects the row.</summary>
    public static int? LenientInt(string? value) =>
        int.TryParse(value?.Trim(), NumberStyles.Integer | NumberStyles.AllowThousands, CultureInfo.InvariantCulture, out var n) ? n : null;
}
