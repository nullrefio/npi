namespace Nullref.NpiData.DataStorage.Entity;

/// <summary>
/// A provider listed in the CMS Opioid Treatment Program Providers file: a Medicare-enrolled OTP. One row per provider; when the file lists an NPI on
/// several rows (one per site) the earliest effective date is kept. Names, addresses and phones in the file are never imported (NPPES has them). The
/// file lists only enrolled programs, so a provider without a row has <b>no data from this source</b>. Written only by the <c>CmsOtpProviders</c> importer.
/// </summary>
public class ProviderOtpEnrollment : AuditableEntityBase
{
    [PrimaryKeyExtended(clustered: false)]
    public Guid Id { get; internal set; } = Guid.NewGuid();

    [Required]
    [Indexed(isUnique: true)]
    public Guid ProviderId { get; set; }

    /// <summary>The "Medicare ID effective date" of the file: since when the program has been enrolled in Medicare.</summary>
    [Required]
    public DateTime EffectiveDate { get; set; }

    // Navigation properties
    public virtual Provider Provider { get; set; }
}
