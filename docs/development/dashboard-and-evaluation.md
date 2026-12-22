# Dashboard integration and local evaluation

The separate ASP.NET Core Blazor Web App in `src/FactoryPulse.Web` uses Interactive Server components and an HTTP client to call the existing API. Only the API accesses PostgreSQL. The solution does not require a new migration, external chart library, CORS policy, or credentials in the web application.

The dashboard filters one supported equipment identifier (COMPRESSOR-001) by metric and optional inclusive source-clock interval. It displays a bounded API page (100, 500, or 1,000 readings), its statistics, a time-ordered trend, and a paginated table. The threshold is obtained from the API; the dashboard does not recalculate or store it. Above-threshold values are highlighted as demonstration conditions, not confirmed faults. Page statistics apply only to the displayed API page. The CSV upload component streams the selected file via multipart HTTP to the API and presents its processing summary and bounded diagnostics. The API remains authoritative for CSV validation and persistence.

## Prerequisites and configuration

- .NET 10 SDK for restore, build and tests; ASP.NET Core 10 runtime for published framework-dependent apps.
- PostgreSQL with the existing development database and committed EF migrations applied.
- Python 3 for sample preparation, HTTP verification and evaluation.
- Original MetroPT-3-format CSV sample (see dataset source and license in the ingestion documentation).
- API `ConnectionStrings:FactoryPulse`: local user secrets (Development only) or environment variable `ConnectionStrings__FactoryPulse` from a protected environment. Never commit credentials.
- API `Thresholds:OilTemperatureUpperLimit` (default 60.0 °C) or `Thresholds__OilTemperatureUpperLimit`.
- Web `Api:BaseUrl` (default `http://127.0.0.1:5080/`) or environment variable `Api__BaseUrl`.
- Use loopback only: API 5080, web 5081. No external access until authentication, authorization, TLS and restricted runtime database access are implemented.

From the root, after adding the web project to the solution and referencing it from the test project:

```bash
dotnet restore FactoryPulse.slnx
dotnet build FactoryPulse.slnx --configuration Release
dotnet test FactoryPulse.slnx --configuration Release --no-build
# On a new development database, apply committed migrations:
ASPNETCORE_ENVIRONMENT=Development dotnet ef database update --project src/FactoryPulse.Api
```

Terminal 1:

```bash
ASPNETCORE_ENVIRONMENT=Development dotnet run --project src/FactoryPulse.Api --configuration Release --no-build -- --urls http://127.0.0.1:5080
```

Terminal 2:

```bash
ASPNETCORE_ENVIRONMENT=Development dotnet run --project src/FactoryPulse.Web --configuration Release --no-build -- --urls http://127.0.0.1:5081
```

Open http://127.0.0.1:5081/ in a browser. Use the original 10,000-row sample before interpreting the results. If necessary, import it from the web page or with the API.

## Integration and qualitative walkthrough

Document what actually occurs, including failures. The following are expected outcomes, not pre-recorded results.

| Task | Expected behavior |
|---|---|
| Open dashboard | First bounded page of oil temperature, readable timestamps and °C units |
| Select motor current / panel pressure | Chart and table use selected metric and A / bar; no threshold evaluation |
| Oil temperature, from 2020-02-01T09:00:00, to 2020-02-01T10:00:00 | Trend and threshold labels; the unchanged original sample contains a reading above 60 °C at 09:13:23 |
| Next API page / previous API page | Bounded results in chronological order |
| Invalid or reversed date filter | Visible HTTP 400 error rather than stale results |
| Date interval with no measurements | Clear empty-state message |
| Reimport the same 10,000-row sample through the UI | 10,000 accepted rows; zero new measurements and 30,000 duplicates if original sample is already stored; one new audit batch |
| Upload an unsupported-header CSV | Visible HTTP 400 error; no records persisted |

For usability, perform a developer-led task walkthrough: assess whether each task can be completed, the clarity of labels and units, feedback for errors, and interpretability of the threshold warning. Record actual observations and limitations. Do not claim a user study or independent participant feedback.

## Quantitative evaluation

With the API running and the original sample stored:

```bash
python3 scripts/verify_measurement_api.py
python3 scripts/verify_threshold_api.py
python3 scripts/evaluate_api_performance.py --repetitions 20
```

The evaluator performs three warm-ups and 20 timed requests for each of two page sizes (100 and 1,000). It checks HTTP status, page size, metric/equipment and ordering. Report median, nearest-rank p95 and maximum response time, returned-reading throughput, and counts below the provisional two-second target. Throughput is total returned readings divided by total timed HTTP duration (not import throughput, and not concurrency capacity). The timed duration includes the response bytes but excludes JSON decoding, assertion work, and UI rendering. Fixed repeated queries may benefit from caches. Open the generated `performance-report.html` from `~/Downloads/FactoryPulse-Evaluation/` for the measured table and graph, and preserve the two CSVs with the report evidence.

## Deployment plan (not public deployment)

A loopback-only on-premises host is the simplest validation environment. A framework-dependent release can be prepared with:

```bash
dotnet publish src/FactoryPulse.Api/FactoryPulse.Api.csproj -c Release -o /path/out/api
dotnet publish src/FactoryPulse.Web/FactoryPulse.Web.csproj -c Release -o /path/out/web
```

Run the resulting DLLs from their published directories, with secrets provided through a protected environment (not the command history or appsettings). Configure API and web URLs with loopback bindings; verify database connectivity and HTTP smoke tests after a reviewed migration. Separate PostgreSQL backup and migration privileges from the restricted runtime account before external use. Version the release artifacts and configuration schema; preserve known-good artifacts and compatible database backups. Automatic rollbacks of schema changes are not assumed safe. Docker/Compose can provide reproducibility in a later deployment iteration, but a container network needs a dedicated web-to-API URL and its own database connection configuration; the loopback default would not address another container. Cloud or public deployment requires reviewed identity, access, network and transport controls. No deployment is demonstrated by merely building or publishing.
