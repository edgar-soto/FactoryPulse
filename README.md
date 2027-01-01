# FactoryPulse

FactoryPulse is a hardware-independent industrial equipment monitoring
proof of concept developed using ASP.NET Core, Blazor, and PostgreSQL.

The application demonstrates how historical industrial measurements can be
validated, normalized, stored, retrieved, and visualized without requiring
access to physical industrial equipment.

## Features

- Historical CSV data ingestion and normalization.
- Input validation, duplicate detection, and conflict handling.
- Import provenance and diagnostic reporting.
- PostgreSQL measurement persistence.
- REST API with filtering and pagination.
- Configurable oil-temperature threshold evaluation.
- Interactive dashboard with historical trends and measurement statistics.
- Automated testing and GitHub Actions continuous integration.

## Technology Stack

| Component | Technology |
|---|---|
| Backend | C#, ASP.NET Core, .NET 10 |
| Frontend | Blazor Interactive Server |
| Database | PostgreSQL |
| Data access | Entity Framework Core, Npgsql |
| Automated testing | xUnit |
| Evaluation tools | Python |
| Version control and CI | Git, GitHub, GitHub Actions |

## System Architecture

FactoryPulse separates presentation, application logic, and persistence.

```text
MetroPT-3 CSV
      |
      v
Blazor Web Application
      |
      | HTTP / REST
      v
ASP.NET Core API
      |
      | Entity Framework Core / Npgsql
      v
PostgreSQL
```

The API is responsible for validation, normalization, persistence,
historical retrieval, and threshold evaluation. The web application
consumes API responses and presents the results to the user.

See the [system architecture documentation](docs/design/system-architecture.md)
for additional design details.

## Dataset

The prototype uses the publicly available MetroPT-3 dataset from the
UCI Machine Learning Repository.

- Source: https://doi.org/10.24432/C5VW3R
- Dataset license: Creative Commons Attribution 4.0 International
- Evaluation sample: 10,000 source records
- Selected measurements:
  - Oil temperature (°C)
  - Motor current (A)
  - Pneumatic panel pressure (bar)

Source timestamps are preserved without assigning an unverified timezone.
Raw datasets and confidential industrial data should not be committed
to the repository.

## Evaluation Results

The integrated prototype was evaluated using automated tests, local
HTTP requests, browser-based system tests, and PostgreSQL verification.

| Metric | Result |
|---|---:|
| Source records imported | 10,000 |
| Stored measurements | 30,000 |
| Duplicate reimport insertions | 0 |
| Automated tests passed | 64/64 |
| HTTP retrieval scenarios passed | 17/17 |
| System test cases passed | 12/12 |
| Oil-temperature readings evaluated | 10,000 |
| Readings above the demonstration threshold | 840 |
| Timed API requests under two seconds | 40/40 |

### Local API Performance

| Readings per request | Median latency | 95th-percentile latency |
|---|---:|---:|
| 100 | 4.81 ms | 6.28 ms |
| 1,000 | 12.54 ms | 16.56 ms |

These results represent sequential requests in a local development
environment. They do not establish production scalability,
concurrent-user capacity, or a service-level agreement.

## Getting Started

### Prerequisites

- .NET 10 SDK
- PostgreSQL
- EF Core command-line tools (`dotnet-ef`, compatible with EF Core 10)
- Python 3
- Original-format MetroPT-3 CSV dataset

### Build and Test

From the repository root:

```bash
dotnet restore FactoryPulse.slnx
dotnet build FactoryPulse.slnx --configuration Release
dotnet test FactoryPulse.slnx --configuration Release --no-build
```

### Database Configuration

Create a local PostgreSQL development database and configure the API
connection string using .NET user secrets or a protected environment
variable.

| Configuration key | Purpose |
|---|---|
| `ConnectionStrings:FactoryPulse` | PostgreSQL connection string |
| `Thresholds:OilTemperatureUpperLimit` | Demonstration threshold; default 60 °C |
| `Api:BaseUrl` | Web application's API address; default `http://127.0.0.1:5080/` |

The corresponding environment variable for the database connection
string is `ConnectionStrings__FactoryPulse`.

For a new local database, apply the committed EF Core migrations:

```bash
ASPNETCORE_ENVIRONMENT=Development \
dotnet ef database update --project src/FactoryPulse.Api
```

Never commit database credentials or development secrets.

### Run the API

In the first terminal:

```bash
ASPNETCORE_ENVIRONMENT=Development \
dotnet run --project src/FactoryPulse.Api \
  --configuration Release --no-build \
  -- --urls http://127.0.0.1:5080
```

### Run the Web Application

In a separate terminal:

```bash
ASPNETCORE_ENVIRONMENT=Development \
dotnet run --project src/FactoryPulse.Web \
  --configuration Release --no-build \
  -- --urls http://127.0.0.1:5081
```

Open http://127.0.0.1:5081 in a browser.

Prepare a sample from the original dataset using:

```bash
python3 scripts/create_metropt_sample.py \
  "/path/to/original-dataset.csv" \
  "$HOME/Downloads/metropt3-sample.csv"
```

Upload the generated file through the Import CSV page.

### Verification

With the original sample imported and the API running:

```bash
python3 scripts/verify_measurement_api.py
python3 scripts/verify_threshold_api.py
python3 scripts/evaluate_api_performance.py --repetitions 20
```

### Local Publication

The API and web application can also be published as separate
framework-dependent .NET applications.

See the [dashboard and deployment documentation](docs/development/dashboard-and-evaluation.md)
for publication commands, configuration requirements, and evaluation
procedures.

## Documentation

- [Dataset analysis](docs/dataset-analysis.md)
- [System architecture](docs/design/system-architecture.md)
- [Version control strategy](docs/design/version-control.md)
- [CSV ingestion](docs/development/csv-ingestion.md)
- [Historical measurement retrieval](docs/development/measurement-retrieval.md)
- [Threshold evaluation](docs/development/threshold-evaluation.md)
- [Dashboard integration and evaluation](docs/development/dashboard-and-evaluation.md)

## Limitations

FactoryPulse is currently a local proof of concept, not a
production-ready industrial monitoring system.

- Uses historical rather than live equipment measurements.
- Supports the selected MetroPT-3 measurement fields.
- Threshold exceedances are demonstration conditions, not confirmed
  equipment faults.
- Authentication, authorization, restricted database runtime permissions,
  and secure external deployment require further implementation.

## Future Development

Potential extensions include:

- Additional equipment and data sources.
- Live industrial connectivity through PLCs or industrial protocols.
- Configurable monitoring and notification rules.
- Authentication and role-based access.
- Containerized deployment.
- Expanded performance and reliability evaluation.

## Author

Edgar Soto