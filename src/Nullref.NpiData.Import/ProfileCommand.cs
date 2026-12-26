using System.Globalization;

namespace Nullref.NpiData.Import;

/// <summary>
/// <c>profile</c>: reads the file without a database and prints what the importer would make of it: row
/// counts, rejects, truncations, taxonomy slot use and the longest value seen per kept text column. Run it on
/// every new monthly file before importing, to see a layout change before it costs a run.
/// </summary>
public static class ProfileCommand
{
    public static ProfileReport Run(string file, long? limit, TextWriter output)
    {
        var header = NppesFileReader.ReadHeader(file);
        var mapper = new NppesRowMapper(header);
        var longest = NppesRowMapper.TextLimits.Keys.ToDictionary(x => x, _ => 0, StringComparer.Ordinal);
        var slots = new int[NppesColumns.TaxonomySlots + 1];
        var rejectReasons = new Dictionary<string, int>(StringComparer.Ordinal);
        long rows = 0, rejected = 0, individuals = 0, organizations = 0, noType = 0, deactivated = 0;

        foreach (var record in NppesFileReader.Read(file))
        {
            rows++;
            foreach (var (column, _) in NppesRowMapper.TextLimits)
            {
                var length = Normalizer.Clean(record.Fields.Length == header.ColumnCount ? record.Fields[header[column]] : null)?.Length ?? 0;
                if (length > longest[column])
                {
                    longest[column] = length;
                }
            }

            try
            {
                var p = mapper.Map(record.Fields);
                slots[p.Taxonomies.Count]++;
                if (p.DeactivationDate is not null) deactivated++;
                switch (p.EntityType)
                {
                    case NpiEntityTypeConstants.Individual: individuals++; break;
                    case NpiEntityTypeConstants.Organization: organizations++; break;
                    default: noType++; break;
                }
            }
            catch (RowRejectedException ex)
            {
                rejected++;
                var key = ex.Message.Length > 80 ? ex.Message[..80] : ex.Message;
                rejectReasons[key] = rejectReasons.GetValueOrDefault(key) + 1;
            }

            if (limit is { } max && rows >= max)
            {
                break;
            }
        }

        output.WriteLine($"Rows:            {rows:N0}");
        output.WriteLine($"Rejected:        {rejected:N0}");
        output.WriteLine($"Individuals:     {individuals:N0}");
        output.WriteLine($"Organizations:   {organizations:N0}");
        output.WriteLine($"No entity type:  {noType:N0}");
        output.WriteLine($"With deactivation date: {deactivated:N0}");
        output.WriteLine("Taxonomy slots per provider:");
        for (var i = 0; i < slots.Length; i++)
        {
            if (slots[i] > 0)
            {
                output.WriteLine($"  {i,2}: {slots[i]:N0}");
            }
        }

        output.WriteLine("Longest value / column limit (truncated count):");
        foreach (var (column, limitLength) in NppesRowMapper.TextLimits)
        {
            output.WriteLine(string.Create(CultureInfo.InvariantCulture, $"  {longest[column],4} / {limitLength,3}  {mapper.Truncations.GetValueOrDefault(column),8:N0}  {column}"));
        }

        foreach (var (reason, count) in rejectReasons.OrderByDescending(x => x.Value).Take(10))
        {
            output.WriteLine($"Reject: {count:N0} x {reason}");
        }

        return new ProfileReport(rows, rejected, individuals, organizations, mapper.Truncations);
    }
}

public sealed record ProfileReport(long Rows, long Rejected, long Individuals, long Organizations, IReadOnlyDictionary<string, int> Truncations);
