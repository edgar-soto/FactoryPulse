# 1. System architecture and design specifications

## 1.1 Architecture and interactions
FactoryPulse is a proposed hardware-independent industrial monitoring application using historical MetroPT-3 compressor data (Davari et al., 2021). A modular monolith is selected for the initial implementation: one ASP.NET Core backend hosts the REST controllers, import workflow, validation, persistence and threshold services. A Blazor dashboard consumes the API, and PostgreSQL stores the normalized records. This approach uses client–server and layered patterns without the operational complexity of independently deployed microservices (Walker, 2022; Letaw, 2024). It is appropriate for a single developer and one supported dataset. The backend owns database access; the dashboard never connects directly to PostgreSQL.

![Proposed component architecture](architecture.png)

![Proposed relational model](er.png)

The ingestion path accepts a bounded CSV upload, parses the expected header, validates and normalizes selected values, and writes accepted measurements through Entity Framework Core (EF Core). The query path accepts an equipment identifier, metric and time interval, retrieves bounded results, evaluates documented threshold rules and returns JSON. The dashboard visualizes these results and import summaries. Source timestamps have no established timezone; they are retained as unspecified source times. Application-generated audit timestamps are recorded separately in UTC. No live PLC communication or predictive diagnosis is included.

## 1.2 Module specifications
The following specifications identify each module's input, output and processing method, including failure handling. These are design commitments, not claims of completed implementation.

**Module specifications**

| Module | Input → output | Method / failure response |
| --- | --- | --- |
| Import API | CSV → batch summary | Bound file size; reject unsupported format. |
| Parser / validation | CSV rows → valid rows, warnings | Check headers, timestamps and finite values; reject malformed rows. |
| Normalization | Valid rows → measurements | Map TP3, Oil_temperature and Motor_current; preserve units. |
| Persistence | Measurements → stored records, counts | EF Core; skip identical repeats; flag conflicts; retain provenance. |
| Query API | Equipment, metric, dates → JSON | Validate interval; filter, sort, paginate. |
| Threshold service | Measurements, rules → flags | Compare with configured limits; preserve readings. |
| Dashboard | JSON → charts and summaries | Show units, time range and flag explanation. |

The persistence design uses Equipment, Measurement and ImportBatch entities. Equipment has many measurements, while each inserted measurement references its originating import batch. A composite unique index on equipment identifier, recorded timestamp and metric prevents two stored values from representing the same measurement identity. EF Core supports composite unique indexes (Microsoft, n.d.). Identical values are skipped; differing values under the same identity are reported as conflicts with the existing and incoming values. No automatic correction is made. The database index is a final safeguard rather than the sole conflict-detection mechanism. An import summary records the dataset identity, processing time, mapping version and outcomes. A separate index ordered by equipment, metric and timestamp may be used if query measurements justify it.

The proposed interfaces are `POST /api/imports` for multipart CSV submission and `GET /api/measurements` for a filtered query. The import response separates row counts from measurement counts. An unsupported header or exceeded limit produces a client error; an invalid query interval is rejected, and a valid query without matching observations returns an empty collection. The API returns bounded diagnostics rather than exposing internal exceptions.

## 1.3 Functional requirements
Following Letaw (2024), requirements specify observable behavior and acceptance evidence. The following requirements refine the Unit 2 plan.

**Functional requirements and acceptance evidence**

| ID | Requirement / acceptance check |
| --- | --- |
| FR-01 | Import supported CSV; accepted sample produces summary. |
| FR-02 | Validate schema and fields; invalid rows reported. |
| FR-03 | Normalize three metrics; verify keys and units. |
| FR-04 | Persist measurements; verify database rows. |
| FR-05 | Skip exact duplicates; flag conflicts; verify repeat import. |
| FR-06 | Query equipment, metric and interval; verify expected results. |
| FR-07 | Display historical trends; verify chart labels. |
| FR-08 | Flag threshold violations; verify boundary cases. |
| FR-09 | Show import outcomes; reconcile counts. |

## 1.4 Nonfunctional requirements
Quality requirements govern how the system operates rather than adding unrelated functionality. Initial performance targets are provisional and will be assessed on existing local hardware with the selected 10,000-row sample. Resource limits are proposed design defaults, subject to verification during development.

**Nonfunctional requirements and acceptance evidence**

| ID / attribute | Requirement / verification |
| --- | --- |
| NFR-01 Maintainability | Document setup and modular interfaces; reproduce locally. |
| NFR-02 Reliability | Test invalid input, repeat imports and threshold boundaries. |
| NFR-03 Security | Limit uploads to 20 MB and 10,000 rows initially; test rejections. |
| NFR-04 Traceability | Record import outcomes and provenance; inspect diagnostics. |
| NFR-05 Performance / scalability | Time 10,000-row import; paginate queries (maximum 1,000 readings). |
| NFR-06 Usability | Show units, timestamps, errors and flag meaning; task walkthrough. |

Security is enforced at the API and persistence boundaries, with file-size and content checks consistent with OWASP Foundation (n.d.). Database credentials are supplied through local secrets or environment variables rather than source control. The database runtime account receives only necessary permissions; migrations can use a separate setup account. Public exposure is excluded until authentication, authorization and secure transport are implemented and reviewed. Valid outliers remain stored, and threshold flags do not constitute diagnoses. These controls support secure development throughout the lifecycle (Souppaya et al., 2022).


## Design sources
- [MetroPT-3 dataset](https://doi.org/10.24432/C5VW3R)
- [Letaw, Handbook of Software Engineering Methods](https://open.oregonstate.education/setextbook/)
- [Walker, 14 software architecture design patterns](https://www.redhat.com/en/blog/14-software-architecture-patterns)
- [EF Core indexes](https://learn.microsoft.com/en-us/ef/core/modeling/indexes)
- [OWASP File Upload Cheat Sheet](https://cheatsheetseries.owasp.org/cheatsheets/File_Upload_Cheat_Sheet.html)
- [NIST SSDF](https://doi.org/10.6028/NIST.SP.800-218)
