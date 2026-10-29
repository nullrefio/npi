using Microsoft.Extensions.Logging;
using Npgsql;

namespace Nullref.NpiData.Import;

/// <summary>
/// The computed tables of the executive release (plan executive phase 1, G1) and the loads that refresh them: billing organizations after the PPEF and public
/// enrollment loads, the market table after those and after NPPES, Doctors and Clinicians and ZIP-to-county, registrations per month with the landing tables. One place
/// for the log lines, so the importers stay short.
/// </summary>
internal static class DerivedTables
{
    internal static async Task RecomputeBillingAndMarket(NpgsqlConnection connection, Guid? runId, DateTime now, ILogger logger, CancellationToken cancellationToken)
    {
        var result = await BillingOrganizations.Recompute(connection, runId, now, cancellationToken);
        logger.LogInformation(
            "Recomputed the billing organizations: {Rows:N0} row(s) from {Reassignments:N0} reassignment(s); dropped {UnresolvedIndividual:N0} with an unknown individual enrollment, {UnresolvedReceiving:N0} with an unknown receiving enrollment, {GivingIsOrganization:N0} given by an organization, {ReceivingIsIndividual:N0} received by an individual, {SamePair:N0} repeating a pair",
            result.Rows, result.Reassignments, result.UnresolvedIndividual, result.UnresolvedReceiving, result.GivingIsOrganization, result.ReceivingIsIndividual, result.SamePair);
        await RecomputeMarket(connection, runId, now, logger, cancellationToken);
        await RecomputeSignals(connection, runId, now, logger, cancellationToken);
    }

    internal static async Task RecomputeSignals(NpgsqlConnection connection, Guid? runId, DateTime now, ILogger logger, CancellationToken cancellationToken)
    {
        var rows = await ProviderSignals.Recompute(connection, runId, now, cancellationToken);
        logger.LogInformation("Recomputed the provider signals: {Rows:N0} row(s)", rows);
    }

    internal static async Task RecomputeMarket(NpgsqlConnection connection, Guid? runId, DateTime now, ILogger logger, CancellationToken cancellationToken)
    {
        var rows = await MarketSupplyCompute.Recompute(connection, runId, now, cancellationToken);
        logger.LogInformation("Recomputed the market supply per county and field: {Rows:N0} row(s)", rows);
    }

    internal static async Task RecomputeRegistrations(NpgsqlConnection connection, Guid? runId, DateTime now, ILogger logger, CancellationToken cancellationToken)
    {
        var rows = await RegistrationMonths.Recompute(connection, runId, now, cancellationToken);
        logger.LogInformation("Recomputed the registrations per month: {Rows:N0} row(s)", rows);
    }
}
