# Hospital price transparency survey (plan W11.0)

Status: **partial. Recorded 2026-10-11. Result: stop and report; nothing built.**

## What was done

- Twelve hospital systems in three states (Georgia, Texas, Minnesota) were chosen **from memory**, not from the `Facility` CCN list: this environment has only mock `Facility` rows, so the plan's "pick hospitals by CCN" could not be followed. The host names were also typed from memory, so a miss can be a wrong host and not a missing file.
- For each, `https://www.<host>/cms-hpt.txt` was requested once. Where a file URL was listed, the response headers (type, size) and the first 120 KB were read.
- Nothing was worked around. A site that answered 403 or failed TLS was recorded as that and left.
- **Not done:** the plan's step 2 (parse ten whole files with a throwaway tool under `tools/hpt-spike/`). Files run from 54 MB to 1.8 GB; only headers and the first rows were read. So the share of dollar amounts versus percentages and algorithms, payer naming across a whole file, and the match against the W-D11 service list are **not measured**.

## Results

| State | System | `cms-hpt.txt` | Listed file | Template | Size | Note |
|---|---|---|---|---|---|---|
| GA | Emory Healthcare | 200, several locations | CSV (tall) | 3.0.0 | 54 MB (Emory University Hospital) | Header row 3 has `billing_class` before `setting`. |
| GA | Piedmont | 200, several locations | ZIP containing a CSV | not opened | not measured | The ZIP was seen (`PK` header); its CSV was not read. |
| GA | Northside | 200, several locations | JSON | not read | not read | The file URL answered **403** with a block page to this client. Left alone. |
| GA | Grady (`grady.org`) | no answer | none | none | none | TLS certificate chain failed from this environment. Not bypassed. |
| TX | Houston Methodist | 200, several locations share one file | JSON (`.ashx`) | 3.0.0 | 62 MB | Same URL listed for different locations. |
| TX | Baylor Scott & White (`baylorscottandwhite.com`) | 200 but an HTML app page | none found | none | none | Probably the wrong host (the system now uses `bswhealth.com`, not tried). |
| TX | Texas Health | 200 | CSV (tall), hosted by a price-index vendor on Azure blob | 3.0.0 | 1.8 GB (Specialty Hospital Fort Worth) | |
| TX | UT Southwestern | 200 | CSV (tall), same vendor | 3.0.0 | 1.5 GB | |
| MN | Allina (`allina.com`) | 200 but an HTML page | none found | none | none | Probably the wrong host. |
| MN | Fairview | 200 | CSV (tall) | 3.0.0 | 828 MB (Range Regional) | |
| MN | Hennepin Healthcare | **403**, a Cloudflare challenge page | none | none | none | Refused. Not worked around. |
| MN | Essentia Health | 200 | CSV (tall) | 3.0.0 | 372 MB | Header uses `license_number | MN` with spaces around the bar. |

## Reading the numbers

- A usable file was both listed and readable for **7 of 12** (58%) and **confirmed as the v3.0.0 template for 6 of 12** (50%). Both are under the plan's 60% line.
- The misses are mostly access (a block page twice, a TLS failure once) or probably wrong hosts (twice). They say little about whether those hospitals publish. A production crawler might see different answers than this environment, and may be treated differently by the bot protection.
- The second stop rule (the median parse needs per-hospital code) is **not triggered by what was read**: every readable file used the same v3.0.0 header, tall CSV or JSON, with small differences (column order, spacing in `license_number | MN`, up to four code slots per row, free-text payer names).
- Files are large. A hospital file of 0.4 to 1.8 GB needs a streaming parser, a host with disk and hours, and a per-hospital refresh; the plan's "aggregate per hospital × code × setting" fits, but the crawl is not small.

## Decision: stop, as the plan says

**No-go for now.** Fewer than 60% were confirmed, and the evidence is too weak either way to build `HospitalPriceSource` and `FacilityStandardCharge`. To get a real answer:

1. Take the hospitals from the real `Facility` table by CCN, three states, at least 20 hospitals, and read each hospital's own `cms-hpt.txt` from the production host.
2. Stream-parse ten files whole (a throwaway tool under `tools/hpt-spike/`) and record the dollar-versus-algorithm share, payer naming and how many W-D11 shoppable codes appear.
3. Re-apply the 60% rule to that sample.

Until then no table, importer or page exists for hospital prices, and the W6 price pages stay Medicare-only.
