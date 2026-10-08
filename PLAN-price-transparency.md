# Plan: negotiated rates (Transparency in Coverage files)

A separate, large project. Companion to `PLAN.md`, the enrichment plans and `PLAN-payer-networks.md`. Read order: `C:\code\standards.md`, `C:\code\jacksontherapy\src\AGENTS.md`, `PLAN.md`, `PLAN-provider-enrichment.md`, `PLAN-payer-networks.md`, then this file. If this plan and the standard disagree, **stop and ask**.

**Prerequisite:** enrichment E1 and E5 are done (E5 provides the HCPCS descriptions and the list of codes each provider actually performs). `PLAN-payer-networks.md` P0–P2 is recommended first; it shares the `Payer` table.

**Recommendation:** run phase T0 (feasibility) before committing to anything else here. This is the most expensive plan in the set by a wide margin.

---

## 1. What it is and the value it adds

### The data
The federal Transparency in Coverage rule requires non-grandfathered group health plans and health insurers (the **commercial / employer** market) to publish, every month, machine-readable JSON files of:
- **In-network negotiated rates**: for every covered item and service, the rate negotiated with each in-network provider, identified by **NPI** and TIN.
- **Out-of-network allowed amounts** (much smaller and sparser).

Schema 2.0 adds a **table-of-contents file** per insurer that lists every rate file and which plans use it.

### Value
- **Price per provider:** "What does {insurer} pay Dr X for an office visit or a knee MRI?", by plan, compared with other providers nearby. No public directory offers this per provider at national scale.
- **Commercial network signal:** a provider with negotiated rates in an insurer's file has a contract with that insurer. This covers the employer market that `PLAN-payer-networks.md` doesn't.
- **Locumfy:** market benchmarks for what services pay in a region by specialty, useful for rate setting and identifying high-value markets.
- **Distinctive content:** price pages per procedure and region are strong for search traffic and for the npidata.cc marketing story.

### Honest limits (shown on the site)
- Files include rates for services a provider never performs, placeholder or zero rates, and percentage/per-diem arrangements that aren't dollar amounts. Only comparable dollar rates are shown, with a caveat.
- A negotiated rate is not a patient's cost (deductibles, coinsurance).
- Coverage is limited to the insurers processed.

---

## 2. What it involves

| Area | Work |
|---|---|
| Scale | One regional insurer publishes roughly 2.5 TB per month of in-network files (hundreds of files averaging several GB). The large national insurers are bigger. Downloading alone is days per insurer per month on a normal connection. |
| Parsing | Streaming JSON over gzip with constant memory (`Utf8JsonReader` over a `GZipStream`); files are single huge JSON objects with `provider_references` that must be resolved against rates. |
| Reduction | The raw data is far too big to store. Keep only: NPIs in `Provider`, a curated service list, dollar `negotiated` rates, professional billing class first, and collapse identical rates across plans. |
| Storage | Even reduced, expect hundreds of millions of rate rows across a few insurers. Recommended: reduced rows as **Parquet files** on disk (`D:\npi\sources\Tic\…`), queried with DuckDB during import; **only aggregates** go to Postgres. |
| Hardware | Fast disk with multiple TB free, sustained bandwidth, long-running jobs. The importer runs on the user's own machine (data then loaded into the live DB, as for other sources). |
| Legal | CPT code **descriptions** are AMA-licensed. Show only descriptions from CMS public files (as E5 already does) or HCPCS Level II; never AMA CPT long descriptors. Confirm before launch. |

Effort estimate: large. Ongoing monthly cost in compute, bandwidth and disk is real.

---

## 3. Decisions to confirm

| # | Decision | Recommendation |
|---|---|---|
| T-D1 | Go / no-go | Decide after T0 using its measured download time, reduced row count and match rate. |
| T-D2 | Insurers | Start with **one mid-size regional insurer** (manageable size), then add national insurers only if T0–T3 hold up. |
| T-D3 | Services | The CMS 500-shoppable-services list (from the TiC rule), plus the top 200 codes by volume from E5. Confirm the list's source and version in T0. |
| T-D4 | Billing class | Professional (provider) rates first. Institutional (facility) rates in T5, linked to `Facility`/organization NPIs. |
| T-D5 | Rate types | Store and show `negotiated` dollar amounts only. Count `percentage`, `per diem`, `fee schedule` and bundles in the run stats, don't display. |
| T-D6 | Storage | Parquet + DuckDB for reduced rows; Postgres holds aggregates per NPI × code × insurer and per region × code × insurer. |
| T-D7 | Refresh | Quarterly (files are monthly, but rates change slowly and each refresh is expensive). |
| T-D8 | Out-of-network files | Skip. |
| T-D9 | Kind | `TicInNetwork` 37 (confirm free). One `ImportRun` per insurer per refresh. |

---

## 4. Data model (Postgres)

| Table | Key fields | Notes |
|---|---|---|
| `TicService` | `Code` 10 (unique), `CodeType` 10 (CPT/HCPCS/MS-DRG…), `ShortDescription` 300 (CMS public source only), `IsShoppable` bool | Curated list (T-D3) |
| `ProviderNegotiatedRate` | `ProviderId` (FK, Cascade, `[Indexed]`), `PayerId` `[Indexed]`, `ServiceCode` 10 `[Indexed]`, `BillingClass` 15, `PlanCount` int, `RateMinDollars` / `RateMedianDollars` / `RateMaxDollars` (decimal 12,2), `ServiceCodeModifier` 10?, `PlaceOfServiceGroup` 20?, `SourceMonth` | Aggregate per NPI × insurer × service across that insurer's plans. Named composite `RateLookup(ServiceCode, PayerId)`. |
| `RegionalRateBenchmark` | `ServiceCode`, `PayerId`?, `State` 2, `Zip3` 3?, `ProviderCount`, `P25` / `Median` / `P75` (decimal 12,2), `SourceMonth` | Precomputed from reduced rows; drives "compared with nearby providers" |

Money is stored as `decimal(12,2)` here because rates have cents (confirm with the standard's money rule; this differs from E-D8's whole dollars).

---

## 5. Phases

### Phase T0: Feasibility spike (decide go / no-go)
1. Pick the T-D2 insurer. Download its table-of-contents file and **one** in-network file.
2. Write a throwaway streaming parser under `tools/tic-spike/` that reduces that file by T-D3/T-D5 and the NPI list, writing Parquet.
3. Record in `docs/tic-feasibility.md`: file sizes, download speed, parse throughput (GB/hour), reduction ratio, rows kept, share of NPIs matched in `Provider`, share of dollar vs other rate types, zero/placeholder rate share, extrapolated full-insurer time and disk.
4. **Stop and report** with a go / no-go recommendation.

### Phase T1: Pipeline
1. `Nullref.NpiData.Import/Sources/Tic/`:
   - `TocReader`: reads the table-of-contents file, lists rate files and plan names.
   - `TicDownloader`: resumable downloads (HTTP range), checksum log, disk-space guard, deletes raw files after successful reduction.
   - `TicRateStreamReader`: constant-memory streaming parser; resolves `provider_references` (in-file and remote) to NPI lists; emits reduced rows.
   - `ParquetSink`: partitioned by insurer/month/service code.
2. Command: `import --source TicInNetwork --payer <slug> [--month yyyy-MM] [--max-files N]`.
3. Run stats on `ImportRun`: files, bytes, rows read, rows kept, by rate type; unmatched NPIs.

### Phase T2: Aggregation and load
DuckDB queries over the Parquet partitions compute `ProviderNegotiatedRate` and `RegionalRateBenchmark` (regions from the provider's NPPES practice location and E6 `ZipGeo`). Load to Postgres by snapshot replace per insurer.

### Phase T3: Services, API, website
- `ProviderModel.NegotiatedRates`: per insurer, up to 20 services the provider most commonly performs (from E5) that have rates, each with min/median/max across plans and the regional median for comparison. `null` when no processed insurer lists the NPI.
- Search filters: `HasRatesFromPayer` (List of slugs). No sort by price in the first release (avoid ranking people by price before the data is proven).
- New endpoint: `GET api/v1/rate?serviceCode=&state=&payer=` returns regional benchmarks (paged), anonymous.
- Website: collapsed "Negotiated rates" profile section with clear caveats; a public "Price for a service in your area" page per service code and state backed by benchmarks.

### Phase T4: More insurers
One at a time, each with its own measured run. Stop adding when monthly processing exceeds the agreed budget of hours/disk.

### Phase T5 (optional): Facility rates
Institutional billing class for hospitals and ASCs, attached to organization NPIs and `Facility`.

---

## 6. Tests
- Streaming parser on small checked-in fixture files: inline and remote `provider_references`, every rate type, nested bundles, malformed JSON mid-file (run error, continue with next file).
- Reduction rules (service list, NPI filter, rate type filter) and aggregation (min/median/max, plan count).
- Disk-space guard and resume after interrupted download.
- Service, API binding, anonymous-access and website component tests as in the other plans; smoke render of a provider with and without rates.

## 7. Definition of done
- [ ] T0 report committed and go decision recorded.
- [ ] One insurer fully processed with run time, disk use, match rate and reduction ratio recorded.
- [ ] Only dollar negotiated rates are shown, each with insurer, month and caveat text.
- [ ] No AMA CPT descriptors anywhere in the database or UI.
- [ ] About page and marketing copy describe the source, refresh cadence, insurers covered and limits.
- [ ] Deviations recorded with "do not fix back": reduced rows in Parquet outside Postgres; aggregates only in Postgres; decimal money for rates; quarterly refresh.
