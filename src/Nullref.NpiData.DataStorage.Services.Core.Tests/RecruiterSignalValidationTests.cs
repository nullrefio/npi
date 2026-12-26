using System.ComponentModel.DataAnnotations;
using Nullref.NpiData.DataStorage.Services.Core.Features.Provider.Models;

namespace Nullref.NpiData.DataStorage.Services.Core.Tests;

/// <summary>The rules on the six recruiter signal filters (executive release, V6).</summary>
public class RecruiterSignalValidationTests
{
    private static List<ValidationResult> Check(ProviderListQueryModel query)
    {
        var results = new List<ValidationResult>();
        Validator.TryValidateObject(query, new ValidationContext(query), results, validateAllProperties: true);
        return results;
    }

    [Fact]
    public void NothingSet_IsValid() => Assert.Empty(Check(new ProviderListQueryModel()));

    [Fact]
    public void AllSixAtTheirOffered_Values_AreValid()
        => Assert.Empty(Check(new ProviderListQueryModel { MinLicenseStateCount = 2, OutOfStateLicenseWithinDays = 90, MinBillingOrganizationCount = 3, MaxGroupSize = 10, MinMedicareVolumePercentile = 90, PracticeAddressChangedWithinDays = 180 }));

    [Theory]
    [InlineData(1)]
    [InlineData(16)]
    public void MinLicenseStateCount_OutOfRange_IsRejected(int value)
        => Assert.Contains(Check(new ProviderListQueryModel { MinLicenseStateCount = value }), x => x.MemberNames.Contains(nameof(ProviderListQueryModel.MinLicenseStateCount)));

    [Theory]
    [InlineData(1)]
    [InlineData(11)]
    public void MinBillingOrganizationCount_OutOfRange_IsRejected(int value)
        => Assert.Contains(Check(new ProviderListQueryModel { MinBillingOrganizationCount = value }), x => x.MemberNames.Contains(nameof(ProviderListQueryModel.MinBillingOrganizationCount)));

    [Theory]
    [InlineData(0)]
    [InlineData(1001)]
    public void MaxGroupSize_OutOfRange_IsRejected(int value)
        => Assert.Contains(Check(new ProviderListQueryModel { MaxGroupSize = value }), x => x.MemberNames.Contains(nameof(ProviderListQueryModel.MaxGroupSize)));

    [Fact]
    public void OutOfStateLicenseWithinDays_NotAnOfferedWindow_IsRejected()
        => Assert.Contains(Check(new ProviderListQueryModel { OutOfStateLicenseWithinDays = 45 }), x => x.MemberNames.Contains(nameof(ProviderListQueryModel.OutOfStateLicenseWithinDays)));

    [Fact]
    public void MinMedicareVolumePercentile_NotAnOfferedStep_IsRejected()
        => Assert.Contains(Check(new ProviderListQueryModel { MinMedicareVolumePercentile = 80 }), x => x.MemberNames.Contains(nameof(ProviderListQueryModel.MinMedicareVolumePercentile)));

    [Fact]
    public void PracticeAddressChangedWithinDays_NotAnOfferedWindow_IsRejected()
        => Assert.Contains(Check(new ProviderListQueryModel { PracticeAddressChangedWithinDays = 365 }), x => x.MemberNames.Contains(nameof(ProviderListQueryModel.PracticeAddressChangedWithinDays)));
}
