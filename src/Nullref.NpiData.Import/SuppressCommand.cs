using Microsoft.EntityFrameworkCore;
using Nullref.NpiData.DataStorage;
using Nullref.NpiData.DataStorage.Entity;
using Nullref.NpiData.Infrastructure;

namespace Nullref.NpiData.Import;

/// <summary>Settings of one <c>suppress</c> run: who, which addresses, and why. All come from the command line.</summary>
public sealed record SuppressOptions
{
    public required string Npi { get; init; }
    public bool Practice { get; init; }
    public bool Mailing { get; init; }
    public string? Reason { get; init; }
    public string? ReviewedBy { get; init; }

    /// <summary>Delete the provider's suppression instead of setting one.</summary>
    public bool Remove { get; init; }
}

/// <summary>
/// <c>suppress</c> (plan W2.2): the operator's only in-house correction. Hides a provider's practice and/or mailing street address from
/// display, for a safety reason the provider documented. There is no public endpoint for this. It writes
/// <see cref="ProviderDisplaySuppression"/>, which no source import touches, so a suppression survives re-imports.
/// The output names the NPI and the flags only: never a name, an address or the reason.
/// </summary>
public static class SuppressCommand
{
    public const int Ok = 0;
    public const int Invalid = 2;
    public const int NotFound = 4;

    public static async Task<int> Run(DataContext context, SuppressOptions options, DateTime utcNow, TextWriter output, TextWriter error, CancellationToken cancellationToken = default)
    {
        var npi = (options.Npi ?? string.Empty).Trim();
        if (!NpiValidator.IsValid(npi))
        {
            error.WriteLine("--Npi must be 10 digits with a valid check digit.");
            return Invalid;
        }

        var provider = await context.Provider.Where(x => x.Npi == npi).Select(x => new { x.Id }).FirstOrDefaultAsync(cancellationToken);
        if (provider is null)
        {
            error.WriteLine($"NPI {npi} is not in the provider table.");
            return NotFound;
        }

        var existing = await context.ProviderDisplaySuppression.FirstOrDefaultAsync(x => x.ProviderId == provider.Id, cancellationToken);
        if (options.Remove)
        {
            if (existing is null)
            {
                output.WriteLine($"NPI={npi} SUPPRESSION=none (nothing to remove)");
                return Ok;
            }

            context.ProviderDisplaySuppression.Remove(existing);
            await context.SaveChangesAsync(cancellationToken);
            output.WriteLine($"NPI={npi} SUPPRESSION=removed");
            return Ok;
        }

        if (!options.Practice && !options.Mailing)
        {
            error.WriteLine("Give --Practice=true, --Mailing=true or both (or --Remove=true).");
            return Invalid;
        }

        var reason = options.Reason?.Trim();
        var reviewedBy = options.ReviewedBy?.Trim();
        if (string.IsNullOrEmpty(reason) || reason.Length > ProviderDisplaySuppression.MaxLengthValues.Reason)
        {
            error.WriteLine($"--Reason is required (1 to {ProviderDisplaySuppression.MaxLengthValues.Reason} characters): the documented safety reason, kept internally.");
            return Invalid;
        }

        if (string.IsNullOrEmpty(reviewedBy) || reviewedBy.Length > ProviderDisplaySuppression.MaxLengthValues.ReviewedBy)
        {
            error.WriteLine($"--ReviewedBy is required (1 to {ProviderDisplaySuppression.MaxLengthValues.ReviewedBy} characters): who approved the request.");
            return Invalid;
        }

        var verb = existing is null ? "added" : "updated";
        if (existing is null)
        {
            existing = new ProviderDisplaySuppression { ProviderId = provider.Id, RequestedDate = utcNow };
            context.ProviderDisplaySuppression.Add(existing);
        }

        existing.SuppressPracticeAddress = options.Practice;
        existing.SuppressMailingAddress = options.Mailing;
        existing.Reason = reason;
        existing.ReviewedBy = reviewedBy;
        await context.SaveChangesAsync(cancellationToken);
        output.WriteLine($"NPI={npi} SUPPRESSION={verb} PRACTICE={options.Practice} MAILING={options.Mailing}");
        return Ok;
    }
}
