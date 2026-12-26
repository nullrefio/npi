# Profile: billing organizations (executive phase 1, G1)

`provider_billing_organization` resolves the CMS PPEF reassignments (which enrollments reassign their Medicare benefits to which) into one row per individual provider and billing organization. **Billing is not employment**: the table says where a clinician sends Medicare payments, not who employs them, and clinicians who do not bill Medicare are not in it.

## Status: not profiled on the full database

This profile was written in an environment without the full local database (9.8 M NPPES rows, 3.9 M reassignments). Only the build-time fixture ran (`Import.Tests/ExecutiveTablesTests`). Run the commands below on the full database and replace this section with the numbers.

```
dotnet run --project Nullref.NpiData.Import -- recompute-billing-orgs
```

The command prints one line:

```
BILLING_ORG_ROWS=n REASSIGNMENTS=n UNRESOLVED_INDIVIDUAL=n UNRESOLVED_RECEIVING=n GIVING_IS_ORGANIZATION=n RECEIVING_IS_INDIVIDUAL=n SAME_PAIR=n
```

| Figure | Where it comes from | Expected (Q3 2026 PPEF profile) | Measured |
|---|---|---|---|
| Reassignments read | `REASSIGNMENTS` | about 3.9 M | not measured |
| Rows kept | `BILLING_ORG_ROWS` | about 3.5 to 3.9 M | not measured |
| Resolved share | `BILLING_ORG_ROWS / REASSIGNMENTS` | to be recorded | not measured |
| Dropped: unknown individual or receiving enrollment | `UNRESOLVED_*` | to be recorded | not measured |
| Dropped: giver is an organization | `GIVING_IS_ORGANIZATION` | to be recorded | not measured |
| Dropped: individual to individual | `RECEIVING_IS_INDIVIDUAL` | about 4,052 | not measured |
| Dropped: repeated pair | `SAME_PAIR` | to be recorded | not measured |

## The 20 largest organizations (a sanity check on names)

```sql
SELECT o.npi, coalesce(o.organization_name, '(no name)') AS name, count(*) AS clinicians
FROM public.provider_billing_organization b
JOIN public.provider o ON o.id = b.organization_provider_id
GROUP BY o.npi, o.organization_name
ORDER BY count(*) DESC, o.npi
LIMIT 20;
```

Not run. Look for a name that is clearly not an employer of clinicians (a billing service or a payer); if one tops the list, the pages must keep saying "bills Medicare through", which they do.

## Index

`ProviderMedicareEnrollment.EnrollmentId` has a new non-unique index, so the two enrollment joins can use it for lookups. The recompute compares the IDs with `COLLATE "C"` (the columns use a non-deterministic collation, which rules out hash joins), which cannot use that default-collation index; the recompute reads whole tables, so it uses hash joins instead. **Check `EXPLAIN (ANALYZE)` on the full database** and record the run time in `Import/AGENTS.md`.
