using Microsoft.Extensions.Logging.Abstractions;
using Npgsql;
using Nullref.NpiData.Import.Sources;
using Nullref.NpiData.Infrastructure.Geolocation;

namespace Nullref.NpiData.Import.Tests;

/// <summary>The geolocation cache fill (E6.1) with a fake gateway against a real database.</summary>
[Collection(PostgresFactAttribute.CollectionName)]
public class ZipGeoImporterTests
{
    private static async Task<long> Scalar(string sql)
    {
        await using var connection = new NpgsqlConnection(PostgresFactAttribute.ConnectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(sql, connection);
        return Convert.ToInt64(await command.ExecuteScalarAsync());
    }

    private static async Task Arrange()
    {
        await Scalar("WITH apc AS (DELETE FROM public.provider_change RETURNING 1), a0 AS (DELETE FROM public.provider_clinician_profile RETURNING 1), a1 AS (DELETE FROM public.provider_group_affiliation RETURNING 1), a2 AS (DELETE FROM public.provider_facility_affiliation RETURNING 1), a3 AS (DELETE FROM public.provider_exclusion RETURNING 1), a4 AS (DELETE FROM public.provider_medicare_enrollment RETURNING 1), a5 AS (DELETE FROM public.provider_order_referring RETURNING 1), a6 AS (DELETE FROM public.provider_opt_out RETURNING 1), a7 AS (DELETE FROM public.provider_revocation RETURNING 1), a8 AS (DELETE FROM public.provider_practice_summary RETURNING 1), a9 AS (DELETE FROM public.provider_part_d_summary RETURNING 1), a10 AS (DELETE FROM public.provider_top_service RETURNING 1), aip AS (DELETE FROM public.provider_industry_payment RETURNING 1), a AS (DELETE FROM public.provider_taxonomy RETURNING 1), bpn AS (DELETE FROM public.provider_medicare_pending RETURNING 1), brv AS (DELETE FROM public.provider_revalidation_due RETURNING 1), samx AS (DELETE FROM public.provider_sam_exclusion RETURNING 1), stmx AS (DELETE FROM public.provider_state_medicaid_exclusion RETURNING 1), plx AS (DELETE FROM public.provider_practice_location RETURNING 1), onx AS (DELETE FROM public.provider_other_name RETURNING 1), epx AS (DELETE FROM public.provider_endpoint RETURNING 1), otpx AS (DELETE FROM public.provider_otp_enrollment RETURNING 1), mipsx AS (DELETE FROM public.provider_mips_score RETURNING 1), b AS (DELETE FROM public.provider RETURNING 1), c AS (DELETE FROM public.import_run_error RETURNING 1), d AS (DELETE FROM public.import_run RETURNING 1), e AS (DELETE FROM public.zip_geo RETURNING 1) SELECT 0");
        await new NppesImporter(PostgresFactAttribute.ConnectionString!, NullLoggerFactory.Instance, TimeProvider.System).Run(new ImportOptions { File = Sample.Path });
    }

    private static Task<ZipGeoResult> Run(FakeGateway gateway, ZipGeoOptions? options = null) =>
        new ZipGeoImporter(PostgresFactAttribute.ConnectionString!, NullLoggerFactory.Instance, TimeProvider.System, gateway).Run(options ?? new ZipGeoOptions());

    [PostgresFact]
    public async Task Run_ResolvesPracticeZips_StoresUnknownOnce_AndRetriesOnlyUnansweredZips()
    {
        await Arrange();
        var gateway = new FakeGateway { ["30342"] = ZipLookupOutcome.Resolved, ["78701"] = ZipLookupOutcome.Unavailable };

        var first = await Run(gateway);

        // sample practice ZIPs: 30342 (US ZIP+4 normalized), 78701; foreign and short ZIPs are not candidates
        Assert.Equal(2, first.Candidates);
        Assert.Equal(1, first.Inserted);
        Assert.Equal(1, first.Unavailable);
        Assert.Equal(1, await Scalar("SELECT count(*) FROM public.zip_geo WHERE zip5 = '30342' AND is_resolved AND latitude = 33.5 AND longitude = -84.5 AND state_code = 'GA'"));
        Assert.Equal(0, await Scalar("SELECT count(*) FROM public.zip_geo WHERE zip5 = '78701'"));
        Assert.Equal(1, await Scalar("SELECT count(*) FROM public.import_run_error e JOIN public.import_run r ON r.id = e.import_run_id WHERE r.file_kind = 15 AND e.message = 'ZIP 78701: gateway unavailable (fake)'"));

        // second run: 30342 is cached, only the unanswered ZIP is asked again; the gateway now says it does not know it
        gateway["78701"] = ZipLookupOutcome.NotFound;
        gateway.Calls.Clear();
        var second = await Run(gateway);
        Assert.Equal(["78701"], gateway.Calls);
        Assert.Equal(1, second.NotFound);
        Assert.Equal(1, await Scalar("SELECT count(*) FROM public.zip_geo WHERE zip5 = '78701' AND NOT is_resolved AND latitude IS NULL"));

        // third run: the unknown ZIP is not retried until 90 days have passed
        gateway.Calls.Clear();
        var third = await Run(gateway);
        Assert.Equal(0, third.Candidates);
        Assert.Empty(gateway.Calls);

        await Scalar("UPDATE public.zip_geo SET resolved_timestamp = now() - interval '91 days' WHERE zip5 = '78701'");
        var fourth = await Run(gateway);
        Assert.Equal(1, fourth.Candidates);
        Assert.Equal(1, fourth.Updated);

        // --RefreshAll asks about every ZIP again
        gateway.Calls.Clear();
        var refresh = await Run(gateway, new ZipGeoOptions { RefreshAll = true });
        Assert.Equal(2, refresh.Candidates);
        Assert.Equal(2, gateway.Calls.Count);
        Assert.Equal(2, await Scalar("SELECT count(*) FROM public.zip_geo"));
    }

    [PostgresFact]
    public async Task Run_DryRun_CallsNothingAndWritesNothing()
    {
        await Arrange();
        var gateway = new FakeGateway { ["30342"] = ZipLookupOutcome.Resolved, ["78701"] = ZipLookupOutcome.Resolved };

        var result = await Run(gateway, new ZipGeoOptions { DryRun = true });

        Assert.Equal(2, result.Candidates);
        Assert.Empty(gateway.Calls);
        Assert.Equal(0, await Scalar("SELECT count(*) FROM public.zip_geo"));
        Assert.Equal(0, await Scalar("SELECT count(*) FROM public.import_run WHERE file_kind = 15"));
    }

    private sealed class FakeGateway : Dictionary<string, ZipLookupOutcome>, IZipGeolocationService
    {
        public List<string> Calls { get; } = [];

        public Task<IReadOnlyList<ZipLocation>> Resolve(IReadOnlyCollection<string> zip5s, CancellationToken cancellationToken = default)
        {
            Calls.AddRange(zip5s);
            IReadOnlyList<ZipLocation> result = zip5s.Select(z => this[z] == ZipLookupOutcome.Resolved
                ? new ZipLocation(z, ZipLookupOutcome.Resolved, 33.5, -84.5, "ga")
                : new ZipLocation(z, this[z], Error: "fake")).ToList();
            return Task.FromResult(result);
        }
    }
}
