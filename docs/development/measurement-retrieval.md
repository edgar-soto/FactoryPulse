# Historical measurement retrieval

`GET /api/measurements` returns stored historical observations as JSON. All query parameters are optional.

| Parameter | Behavior |
| --- | --- |
| `equipmentId` | Exact equipment identifier, 1–80 characters. Unknown identifiers return no records. |
| `metric` | Exact supported key: `oil_temperature`, `motor_current`, `pneumatic_panel_pressure`. |
| `from` | Inclusive start, source-clock ISO date and time, e.g. `2020-02-01T00:00:00`. |
| `to` | Inclusive end; must not precede `from`. |
| `limit` | Default 100, range 1–1000. |
| `offset` | Default 0, range 0–1000000. |

Time filters accept seconds with optional fractional seconds (up to six digits) and no timezone offsets or `Z`. The dataset has no established timezone; the API preserves source-clock values. An explicitly empty or repeated supported parameter is rejected. Unrecognized parameter names are ignored. Invalid inputs return HTTP 400 (model-binding errors may use standard ASP.NET Core problem details). Valid queries with no matches return HTTP 200 with `items: []`.

The response includes `limit`, `offset`, `count` (returned items, not a total count), `hasMore`, and `items`. Each item includes `id`, `equipmentId`, `recordedAt`, `metricKey`, `value`, `unit`, `condition`, and `upperThreshold`. When `hasMore` is true, advance `offset` by the returned `count` within the supported offset range. Results are ordered by source timestamp then measurement ID. Offset paging assumes a stable dataset; concurrent imports may shift page boundaries. The service projects only required fields and uses no-tracking EF Core queries. It reads at most one extra item to determine `hasMore` without a separate count query.

## Local verification

With the committed migrations applied and a sample already imported, start the API on loopback:

```bash
ASPNETCORE_ENVIRONMENT=Development dotnet run --project src/FactoryPulse.Api -- --urls http://127.0.0.1:5080
```

In another terminal:

```bash
curl -sS -w '\nHTTP %{http_code}\nTotal seconds: %{time_total}\n' 'http://127.0.0.1:5080/api/measurements?equipmentId=COMPRESSOR-001&metric=oil_temperature&limit=3'
curl -sS 'http://127.0.0.1:5080/api/measurements?equipmentId=COMPRESSOR-001&metric=motor_current&from=2020-02-01T00:00:00&to=2020-02-01T00:00:10'
curl -sS 'http://127.0.0.1:5080/api/measurements?metric=oil_temperature&limit=3&offset=3'
```

On the documented sample the first query returns three oil-temperature readings, the second returns two motor-current readings, and the third returns the next three oil-temperature readings. Verify unknown equipment, unsupported metric, reversed interval, and page-size limits separately. The provisional local response-time target is under two seconds per representative query, not a guaranteed SLA.

Automated tests cover request validation, query composition against in-memory objects, and Npgsql SQL translation without connecting to a database. These tests do not replace HTTP and PostgreSQL verification. The API does not modify measurements, but the separate restricted database runtime account and external authentication remain outstanding. Keep the service local-only. Threshold evaluation is applied to the returned page; see [threshold evaluation](threshold-evaluation.md). Dashboard functionality remains planned.

For a repeatable local HTTP check against the original 10,000-row sample, run `python3 scripts/verify_measurement_api.py` while the API is running. It verifies status codes, actual sample values, pagination, input validation and observed request times. It assumes the original sample is present with no additional oil-temperature readings.
