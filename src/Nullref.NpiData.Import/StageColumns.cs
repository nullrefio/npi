using NpgsqlTypes;

namespace Nullref.NpiData.Import;

/// <summary>Values shared by every row of one merge batch.</summary>
internal sealed record BatchContext(Guid RunId, DateTime Now, string User, bool WriteChanges = false);

/// <summary>One column of <c>stage.provider</c>: its name, its Npgsql type and how to read it from a row.</summary>
internal sealed record StageColumn(string Name, NpgsqlDbType Type, Func<NppesProvider, BatchContext, object?> Get);

/// <summary>
/// The columns written by <c>COPY</c> into <c>stage.provider</c>, in order. The names must match the EF model's
/// <c>provider</c> table exactly: <c>StageColumnsTests</c> compares them, so a column added to the entity fails a
/// test instead of failing halfway through an import.
/// </summary>
internal static class StageColumns
{
    public static readonly IReadOnlyList<StageColumn> Provider =
    [
        new("id", NpgsqlDbType.Uuid, (_, _) => Guid.NewGuid()),
        new("npi", NpgsqlDbType.Varchar, (p, _) => p.Npi),
        new("entity_type", NpgsqlDbType.Integer, (p, _) => (int)p.EntityType),
        new("last_name", NpgsqlDbType.Varchar, (p, _) => p.LastName),
        new("first_name", NpgsqlDbType.Varchar, (p, _) => p.FirstName),
        new("middle_name", NpgsqlDbType.Varchar, (p, _) => p.MiddleName),
        new("name_suffix", NpgsqlDbType.Varchar, (p, _) => p.NameSuffix),
        new("organization_name", NpgsqlDbType.Varchar, (p, _) => p.OrganizationName),
        new("credential", NpgsqlDbType.Varchar, (p, _) => p.Credential),
        new("credential_normalized", NpgsqlDbType.Varchar, (p, _) => p.CredentialNormalized),
        new("sex", NpgsqlDbType.Integer, (p, _) => (int)p.Sex),
        new("other_last_name", NpgsqlDbType.Varchar, (p, _) => p.OtherLastName),
        new("other_first_name", NpgsqlDbType.Varchar, (p, _) => p.OtherFirstName),
        new("other_name_type", NpgsqlDbType.Integer, (p, _) => p.OtherNameType is { } t ? (int)t : null),
        new("practice_address_line1", NpgsqlDbType.Varchar, (p, _) => p.PracticeAddressLine1),
        new("practice_address_line2", NpgsqlDbType.Varchar, (p, _) => p.PracticeAddressLine2),
        new("practice_city", NpgsqlDbType.Varchar, (p, _) => p.PracticeCity),
        new("practice_state", NpgsqlDbType.Varchar, (p, _) => p.PracticeState),
        new("practice_postal_code", NpgsqlDbType.Varchar, (p, _) => p.PracticePostalCode),
        new("practice_postal_code5", NpgsqlDbType.Varchar, (p, _) => p.PracticePostalCode5),
        new("practice_country_code", NpgsqlDbType.Varchar, (p, _) => p.PracticeCountryCode),
        new("practice_phone", NpgsqlDbType.Varchar, (p, _) => p.PracticePhone),
        new("mailing_address_line1", NpgsqlDbType.Varchar, (p, _) => p.MailingAddressLine1),
        new("mailing_address_line2", NpgsqlDbType.Varchar, (p, _) => p.MailingAddressLine2),
        new("mailing_city", NpgsqlDbType.Varchar, (p, _) => p.MailingCity),
        new("mailing_state", NpgsqlDbType.Varchar, (p, _) => p.MailingState),
        new("mailing_postal_code", NpgsqlDbType.Varchar, (p, _) => p.MailingPostalCode),
        new("mailing_phone", NpgsqlDbType.Varchar, (p, _) => p.MailingPhone),
        new("authorized_official_first_name", NpgsqlDbType.Varchar, (p, _) => p.AuthorizedOfficialFirstName),
        new("authorized_official_last_name", NpgsqlDbType.Varchar, (p, _) => p.AuthorizedOfficialLastName),
        new("authorized_official_title", NpgsqlDbType.Varchar, (p, _) => p.AuthorizedOfficialTitle),
        new("authorized_official_phone", NpgsqlDbType.Varchar, (p, _) => p.AuthorizedOfficialPhone),
        new("primary_taxonomy_code", NpgsqlDbType.Varchar, (p, _) => p.PrimaryTaxonomyCode),
        new("enumeration_date", NpgsqlDbType.TimestampTz, (p, _) => p.EnumerationDate),
        new("last_update_date", NpgsqlDbType.TimestampTz, (p, _) => p.LastUpdateDate),
        new("certification_date", NpgsqlDbType.TimestampTz, (p, _) => p.CertificationDate),
        new("deactivation_date", NpgsqlDbType.TimestampTz, (p, _) => p.DeactivationDate),
        new("reactivation_date", NpgsqlDbType.TimestampTz, (p, _) => p.ReactivationDate),
        new("source_hash", NpgsqlDbType.Varchar, (p, _) => p.SourceHash),
        new("last_import_run_id", NpgsqlDbType.Uuid, (_, c) => c.RunId),
        new("created_by", NpgsqlDbType.Varchar, (_, c) => c.User),
        new("created_timestamp", NpgsqlDbType.TimestampTz, (_, c) => c.Now),
        new("modified_by", NpgsqlDbType.Varchar, (_, c) => c.User),
        new("modified_timestamp", NpgsqlDbType.TimestampTz, (_, c) => c.Now),
    ];

    /// <summary>The columns the update statement may change: everything except identity and creation audit.</summary>
    public static IEnumerable<string> Updatable { get; } = Provider
        .Select(x => x.Name)
        .Where(x => x is not ("id" or "npi" or "created_by" or "created_timestamp"));
}
