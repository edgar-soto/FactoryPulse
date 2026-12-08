# MetroPT-3 CSV ingestion

This local proof of concept uses the historical MetroPT-3 dataset (https://doi.org/10.24432/C5VW3R), CC BY 4.0. The first 10,000 source records can be extracted with `scripts/create_metropt_sample.py`. Do not commit raw datasets or credentials. The importer accepts the original 17-column layout, including the unnamed leading index. It maps TP3 to `pneumatic_panel_pressure` (bar), Oil_temperature to `oil_temperature` (°C), and Motor_current to `motor_current` (A). Other fields are not interpreted. The source timestamp is preserved as an unspecified-zone clock value. UTC is used only for import audit timestamps. No fault diagnosis or live feed is provided.

## Local setup

From the repository root with the PostgreSQL development database configured and the EF Core CLI installed:

```bash
dotnet build FactoryPulse.slnx
dotnet test FactoryPulse.slnx
ASPNETCORE_ENVIRONMENT=Development dotnet ef migrations add AddImportTracking --project src/FactoryPulse.Api
ASPNETCORE_ENVIRONMENT=Development dotnet ef database update --project src/FactoryPulse.Api
ASPNETCORE_ENVIRONMENT=Development dotnet run --project src/FactoryPulse.Api -- --urls http://127.0.0.1:5080
```

Generate the migration only once; later checkouts should apply the committed migration rather than generate it again.

In a separate terminal:

```bash
python3 scripts/create_metropt_sample.py '/path/to/MetroPT3(AirCompressor).csv' "$HOME/Downloads/metropt3-sample.csv"
curl -sS -w '\nHTTP %{http_code}\nTotal seconds: %{time_total}\n' -F "file=@$HOME/Downloads/metropt3-sample.csv" http://127.0.0.1:5080/api/imports
```

Repeat the same curl command to verify idempotence. The initial target on an empty database is 30,000 inserted measurements, with zero additional inserts on reimport. Each successful processing attempt stores an ImportBatch, even when every reading is a duplicate. The SHA-256 describes the uploaded sample bytes, not the original full dataset. Each inserted measurement links to its originating batch. Existing values are never automatically corrected. An import batch retains up to 100 diagnostic entries, including existing/incoming conflict values, plus the total diagnostic count; this is not a complete per-record audit log.

## Limits and validation

- 20,000,000 file bytes (20 MB decimal); request envelope limit 21,000,000 bytes. Uploads larger than the envelope may be rejected by the HTTP server before controller execution.
- At most 10,000 nonblank logical data records. Blank physical lines are ignored by the CSV parser. File-level schema, quoting, encoding and row-limit errors prevent persistence. Other invalid records are counted and rejected individually.
- Missing individual readings are counted without invented replacements; a missing timestamp, nonfinite or invalid number, incorrect column count, or all three readings missing rejects the entire row.
- The import uses one transaction and a unique measurement identity index. Repeated identical values are skipped, conflicts preserve the first stored or accepted value. Concurrent database conflicts return HTTP 409; retry after the other import finishes.
- For every completed batch: `rowsProcessed = acceptedRows + rejectedRows` and `3 × rowsProcessed = insertedMeasurements + duplicateMeasurements + conflictingMeasurements + missingMeasurements + rejectedMeasurements`. Accepted rows are structurally valid rows, including rows whose measurements are duplicates or conflicts. Rejected measurement counts represent three potential metric slots per rejected row.
- Diagnostics report the one-based logical data-record ordinal, not necessarily a physical file line. User-facing errors do not include the raw field value.

## Verify persistence

```sql
SELECT COUNT(*) FROM "Measurements";
SELECT "MetricKey", "Unit", COUNT(*) FROM "Measurements" GROUP BY "MetricKey", "Unit" ORDER BY "MetricKey";
SELECT "FileName", "RowsProcessed", "InsertedMeasurements", "DuplicateMeasurements", "ConflictingMeasurements" FROM "ImportBatches" ORDER BY "ImportedAtUtc";
```

Parser tests do not establish operational PostgreSQL behavior. Verify the actual import and duplicate/conflict behavior locally before claiming success. The dedicated restricted runtime account and authenticated external access remain outstanding; keep the service local-only. The controller accepts an uploaded file and returns a processing summary, not a query or dashboard.
