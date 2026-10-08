namespace Nullref.NpiData.DataStorage.Services.Core;

/// <summary>
/// Lengths for model strings that have no single backing column (composed or computed values).
/// A model string backed by a column reuses that entity's <c>MaxLengthValues</c> constant instead.
/// </summary>
public static class ModelMaxLengthValues
{
    /// <summary>
    /// "LAST, First Middle Suffix" composed from the name columns (35 + 35 + 20 + 5 plus separators), or the
    /// organization name (100). Rounded up.
    /// </summary>
    public const int DisplayName = 120;

    /// <summary>A free-text search box value ("john smith"); longer input is not a real name.</summary>
    public const int SearchText = 100;

    /// <summary>The specialty text a caller types ("cardio").</summary>
    public const int SpecialtyText = 100;

    /// <summary>A US ZIP or ZIP+4 as typed (<c>30342</c>, <c>30342-1234</c>).</summary>
    public const int PostalCodeFilter = 10;

    /// <summary>A phone number as typed, before it is reduced to digits.</summary>
    public const int PhoneFilter = 20;

    /// <summary>An import run's message, cut to a length that fits a response.</summary>
    public const int ImportRunMessage = 2000;
}
