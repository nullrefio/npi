using NpgsqlTypes;

namespace Nullref.NpiData.Import.Sources;

/// <summary>One column of a staging table: name, Npgsql type and, for text, its length.</summary>
/// <param name="Name">Snake-case column name, as written in <c>COPY</c>.</param>
/// <param name="Type">The Npgsql type written by binary <c>COPY</c>.</param>
/// <param name="Length">Maximum length of a <see cref="NpgsqlDbType.Varchar"/> column.</param>
/// <param name="NotNull">Whether the column is <c>NOT NULL</c>.</param>
public sealed record StageField(string Name, NpgsqlDbType Type, int? Length = null, bool NotNull = false)
{
    internal string SqlType => Type switch
    {
        NpgsqlDbType.Varchar => Length is { } n ? $"varchar({n})" : "text",
        NpgsqlDbType.Integer => "integer",
        NpgsqlDbType.Bigint => "bigint",
        NpgsqlDbType.Smallint => "smallint",
        NpgsqlDbType.Double => "double precision",
        NpgsqlDbType.Numeric => "numeric",
        NpgsqlDbType.Boolean => "boolean",
        NpgsqlDbType.TimestampTz => "timestamptz",
        NpgsqlDbType.Date => "date",
        NpgsqlDbType.Uuid => "uuid",
        _ => throw new NotSupportedException($"Stage column type {Type} is not supported."),
    };

    internal string Ddl => $"{Name} {SqlType}{(Type == NpgsqlDbType.Varchar ? " COLLATE \"C\"" : string.Empty)}{(NotNull ? " NOT NULL" : string.Empty)}";
}

/// <summary>
/// A staging table <c>stage.&lt;name&gt;</c> of one source. Unlogged, no keys, text columns under <c>COLLATE "C"</c> so
/// batch-side joins can hash (the NPI join to <c>provider</c> uses <c>COLLATE ci_collation</c> explicitly, see
/// <c>Import/AGENTS.md</c>). The importer drops and recreates it at the start of every run from this definition, so the
/// <c>COPY</c> column list and the table can never drift apart.
/// </summary>
public sealed record StageTable(string Name, IReadOnlyList<StageField> Columns)
{
    public string QualifiedName => "stage." + Name;

    internal string DropSql => $"DROP TABLE IF EXISTS {QualifiedName}";

    internal string CreateSql => $"CREATE UNLOGGED TABLE {QualifiedName} ({string.Join(", ", Columns.Select(x => x.Ddl))})";

    internal string CopySql => $"COPY {QualifiedName} ({string.Join(", ", Columns.Select(x => x.Name))}) FROM STDIN (FORMAT BINARY)";
}

/// <summary>Where a source's mapper writes its stage rows.</summary>
public interface IStageSink
{
    /// <summary>Adds one row to the named stage table. Values must be in column order; null is NULL.</summary>
    void Add(string table, params object?[] values);
}
