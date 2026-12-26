using System.Text;

namespace Nullref.NpiData.DataStorage.Services.Core.Features.Provider.Utilities;

/// <summary>
/// The small CSV reader and writer behind verify-batch and export. Reading follows RFC 4180 (quoted fields, doubled quotes, line breaks inside quotes);
/// writing quotes what needs it and neutralizes spreadsheet formulas.
/// </summary>
public static class BulkCsv
{
    /// <summary>Reads every record. Blank lines are skipped. A leading byte-order mark is ignored. Throws <see cref="FormatException"/> on an unterminated quote.</summary>
    public static List<List<string>> Read(string text)
    {
        var records = new List<List<string>>();
        var record = new List<string>();
        var field = new StringBuilder();
        var inQuotes = false;
        var fieldWasQuoted = false;
        var i = text.Length > 0 && text[0] == '﻿' ? 1 : 0;

        void EndField()
        {
            record.Add(fieldWasQuoted ? field.ToString() : field.ToString().Trim());
            field.Clear();
            fieldWasQuoted = false;
        }

        void EndRecord()
        {
            EndField();
            if (record.Count > 1 || record[0].Length > 0)
            {
                records.Add(record);
            }

            record = [];
        }

        for (; i < text.Length; i++)
        {
            var c = text[i];
            if (inQuotes)
            {
                if (c == '"')
                {
                    if (i + 1 < text.Length && text[i + 1] == '"')
                    {
                        field.Append('"');
                        i++;
                    }
                    else
                    {
                        inQuotes = false;
                    }
                }
                else
                {
                    field.Append(c);
                }

                continue;
            }

            switch (c)
            {
                case '"' when field.ToString().Trim().Length == 0:
                    field.Clear();
                    inQuotes = true;
                    fieldWasQuoted = true;
                    break;
                case ',':
                    EndField();
                    break;
                case '\r':
                    break;
                case '\n':
                    EndRecord();
                    break;
                default:
                    field.Append(c);
                    break;
            }
        }

        if (inQuotes)
        {
            throw new FormatException("The file has a quoted value that is never closed.");
        }

        if (field.Length > 0 || record.Count > 0)
        {
            EndRecord();
        }

        return records;
    }

    /// <summary>
    /// One cell, quoted when it holds a comma, quote or line break. A value that a spreadsheet would run as a formula (it starts with
    /// <c>=</c>, <c>+</c>, <c>-</c>, <c>@</c>, tab or CR) gets a leading apostrophe, so a name taken from a public file cannot execute when opened in Excel.
    /// </summary>
    public static string Cell(string? value)
    {
        if (string.IsNullOrEmpty(value))
        {
            return string.Empty;
        }

        if (value[0] is '=' or '+' or '-' or '@' or '\t' or '\r')
        {
            value = "'" + value;
        }

        return value.IndexOfAny([',', '"', '\r', '\n']) >= 0 ? "\"" + value.Replace("\"", "\"\"") + "\"" : value;
    }

    /// <summary>One CSV line (CRLF-terminated).</summary>
    public static string Line(IEnumerable<string?> cells) => string.Join(',', cells.Select(Cell)) + "\r\n";

    public static string Yes(bool value) => value ? "Yes" : "No";

    public static string Date(NodaTime.LocalDate? value) => value?.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture) ?? string.Empty;
}
