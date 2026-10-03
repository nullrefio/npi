# End-to-end tests

Prerequisites: PostgreSQL with `npidata` loaded (`dotnet run --project ../Nullref.NpiData.Import -- import --file <nppes.csv> --limit 50000`)
and the RestApi running on http://localhost:6240. Then `npm run test:e2e:install` once and `npm run test:e2e`.
The tests look up the first loaded provider through the API, so they do not depend on a particular NPI.
