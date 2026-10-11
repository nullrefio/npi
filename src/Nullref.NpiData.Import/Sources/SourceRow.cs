using System.Globalization;

namespace Nullref.NpiData.Import.Sources;

/// <summary>
/// One data record, readable only through the source's mapped columns. Cleaning follows <see cref="Normalizer"/>: empty and
/// <c>&lt;UNAVAIL&gt;</c> are null. A malformed value throws <see cref="RowRejectedException"/>; the importer records the row and moves on.
/// </summary>
public sealed class SourceRow
{
    private readonly string[] _fields;
    private readonly SourceHeader _header;
    private readonly SourceStats _stats;

    internal SourceRow(long rowNumber, string[] fields, SourceHeader header, SourceStats stats)
    {
        RowNumber = rowNumber;
        _fields = fields;
        _header = header;
        _stats = stats;
    }

    /// <summary>1-based number of the data row (the header is not counted).</summary>
    public long RowNumber { get; }

    public SourceStats Stats => _stats;

    /// <summary>The raw, uncleaned value of a mapped column. Throws for a column that is not mapped.</summary>
    public string? Raw(string column)
    {
        if (!_header.Columns.Mapped.Contains(column))
        {
            throw new InvalidOperationException($"Column '{column}' is not mapped for this source, so it cannot be read (plan principle 4).");
        }

        return _header.Contains(column) ? _fields[_header[column]] : null;
    }

    /// <summary>The 10 digit NPI of the row when it has one (for naming a rejected row), else null. Never throws.</summary>
    public string? NpiOrNull()
    {
        var column = _header.Columns.NpiColumn;
        if (column is null || !_header.Contains(column))
        {
            return null;
        }

        var value = Normalizer.Clean(_fields[_header[column]]);
        return value is { Length: 10 } && value.All(char.IsAsciiDigit) ? value : null;
    }

    /// <summary>The required 10 digit NPI of the row.</summary>
    public string Npi()
    {
        var column = _header.Columns.NpiColumn ?? throw new InvalidOperationException("The source declares no NPI column.");
        var value = Normalizer.Clean(Raw(column));
        if (value is null || value.Length != 10 || !value.All(char.IsAsciiDigit))
        {
            throw new RowRejectedException($"'{(value is { Length: <= 10 } ? value : "(too long)")}' is not a 10 digit NPI.", null);
        }

        return value;
    }

    /// <summary>
    /// Free text: cleaned, cut to <paramref name="maxLength"/> (counted), and rejected when it looks like a social security
    /// number (<see cref="SsnGuard"/>).
    /// </summary>
    public string? Text(string column, int maxLength = int.MaxValue)
    {
        var cleaned = Normalizer.Clean(Raw(column), maxLength, out var truncated);
        if (truncated)
        {
            _stats.Truncated(column);
        }

        if (SsnGuard.LooksLikeSsn(cleaned))
        {
            throw new RowRejectedException($"Column '{column}' holds a value that looks like a social security number; the row was not imported.", NpiOrNull());
        }

        return cleaned;
    }

    /// <summary>A code or identifier: cleaned and cut like <see cref="Text"/>, but not SSN-guarded (a ZIP+4 is nine digits).</summary>
    public string? Code(string column, int maxLength = int.MaxValue)
    {
        var cleaned = Normalizer.Clean(Raw(column), maxLength, out var truncated);
        if (truncated)
        {
            _stats.Truncated(column);
        }

        return cleaned;
    }

    /// <summary>Digits only (phone numbers, ZIP codes); null when none remain.</summary>
    public string? Digits(string column, int maxLength = int.MaxValue)
    {
        var cleaned = Normalizer.Clean(Raw(column));
        if (cleaned is null)
        {
            return null;
        }

        var digits = new string(cleaned.Where(char.IsAsciiDigit).ToArray());
        if (digits.Length == 0)
        {
            return null;
        }

        if (digits.Length > maxLength)
        {
            _stats.Truncated(column);
            digits = digits[..maxLength];
        }

        return digits;
    }

    public int? Int(string column)
    {
        var cleaned = Normalizer.Clean(Raw(column));
        if (cleaned is null)
        {
            return null;
        }

        return int.TryParse(cleaned, NumberStyles.Integer | NumberStyles.AllowThousands, CultureInfo.InvariantCulture, out var value)
            ? value
            : throw new RowRejectedException($"Column '{column}': '{Short(cleaned)}' is not a whole number.", NpiOrNull());
    }

    public long? Long(string column)
    {
        var cleaned = Normalizer.Clean(Raw(column));
        if (cleaned is null)
        {
            return null;
        }

        return long.TryParse(cleaned, NumberStyles.Integer | NumberStyles.AllowThousands, CultureInfo.InvariantCulture, out var value)
            ? value
            : throw new RowRejectedException($"Column '{column}': '{Short(cleaned)}' is not a whole number.", NpiOrNull());
    }

    /// <summary>A count that CMS may write as <c>15</c> or <c>15.0</c> (rounded to a whole number); empty is null (suppressed), malformed rejects the row.</summary>
    public long? Count(string column)
    {
        var cleaned = Normalizer.Clean(Raw(column));
        if (cleaned is null)
        {
            return null;
        }

        return decimal.TryParse(cleaned, NumberStyles.Number, CultureInfo.InvariantCulture, out var value) && value >= 0
            ? (long)Math.Round(value, MidpointRounding.AwayFromZero)
            : throw new RowRejectedException($"Column '{column}': '{Short(cleaned)}' is not a count.", NpiOrNull());
    }

    /// <summary>A decimal number such as <c>12.5</c> or <c>1,234.5</c>; empty is null, malformed rejects the row.</summary>
    public decimal? Decimal(string column)
    {
        var cleaned = Normalizer.Clean(Raw(column));
        if (cleaned is null)
        {
            return null;
        }

        return decimal.TryParse(cleaned, NumberStyles.Number, CultureInfo.InvariantCulture, out var value)
            ? value
            : throw new RowRejectedException($"Column '{column}': '{Short(cleaned)}' is not a number.", NpiOrNull());
    }

    /// <summary>A whole number of dollars from <c>1234</c>, <c>1,234.56</c> or <c>$1,234.56</c> (rounded to the nearest dollar).</summary>
    public long? Dollars(string column)
    {
        var cleaned = Normalizer.Clean(Raw(column));
        if (cleaned is null)
        {
            return null;
        }

        return decimal.TryParse(cleaned.TrimStart('$'), NumberStyles.Number, CultureInfo.InvariantCulture, out var value)
            ? (long)Math.Round(value, MidpointRounding.AwayFromZero)
            : throw new RowRejectedException($"Column '{column}': '{Short(cleaned)}' is not an amount.", NpiOrNull());
    }

    /// <summary><c>Y</c>/<c>N</c>, <c>Yes</c>/<c>No</c>, <c>1</c>/<c>0</c>, <c>true</c>/<c>false</c>; null when empty.</summary>
    public bool? Bool(string column)
    {
        var cleaned = Normalizer.Clean(Raw(column));
        if (cleaned is null)
        {
            return null;
        }

        return cleaned.ToUpperInvariant() switch
        {
            "Y" or "YES" or "1" or "TRUE" or "T" => true,
            "N" or "NO" or "0" or "FALSE" or "F" => false,
            _ => throw new RowRejectedException($"Column '{column}': '{Short(cleaned)}' is not a yes/no value.", NpiOrNull()),
        };
    }

    /// <summary>A date in one of <paramref name="formats"/> (default <c>MM/dd/yyyy</c> and <c>yyyy-MM-dd</c>), as UTC midnight. Empty is null; malformed rejects the row.</summary>
    public DateTime? Date(string column, params string[] formats)
    {
        var cleaned = Normalizer.Clean(Raw(column));
        if (cleaned is null)
        {
            return null;
        }

        string[] accepted = formats.Length > 0 ? formats : ["MM/dd/yyyy", "M/d/yyyy", "yyyy-MM-dd", "yyyyMMdd"];
        return DateTime.TryParseExact(cleaned, accepted, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal, out var value)
            ? value
            : throw new RowRejectedException($"Column '{column}': '{Short(cleaned)}' is not a valid date.", NpiOrNull());
    }

    private static string Short(string value) => SsnGuard.LooksLikeSsn(value) ? "(value withheld)" : value.Length > 30 ? value[..30] + "..." : value;
}
