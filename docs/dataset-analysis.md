# FactoryPulse - Dataset Analysis and Initial Requirements

**Project:** FactoryPulse (MSIT 5910 Capstone)  
**Status:** Initial dataset analysis complete - based on a 10,000-record sample  
**Scope:** One supported dataset and one equipment asset for the initial implementation

## 1. Dataset Overview

- **Dataset:** MetroPT-3 Dataset
- **Source:** UCI Machine Learning Repository, https://archive.ics.uci.edu/dataset/791/metropt+3+dataset
- **Dataset DOI:** https://doi.org/10.24432/C5VW3R
- **License:** Creative Commons Attribution 4.0 (CC BY 4.0); retain attribution and note transformations.
- **Equipment:** Air compressor (Air Production Unit) from an operating metro train.
- **Published size:** 1,516,948 records with 15 sensor features; the file also has a timestamp and index column.
- **Format:** CSV; time-series measurements.
- **Use in FactoryPulse:** Import historical sensor measurements for development and repeatable functional testing. The dataset is **not** a live monitoring feed.

### Initial CSV observations

The supplied CSV header contains an unnamed leading index column followed by `timestamp`, pressure measurements, `Oil_temperature`, `Motor_current`, and digital signals. The two example timestamps provided are ten seconds apart. This does **not** establish a guaranteed sampling interval for the full dataset. The unnamed first column will be ignored as a measurement but may be retained for import diagnostics.

## 2. Selected Measurements

| Source column | FactoryPulse metric key | Description | Data type | Expected source unit |
| --- | --- | --- | --- | --- |
| `timestamp` | `recordedAt` | Time the record was captured | Date/time | No timezone specified in sample |
| `TP3` | `pneumatic_panel_pressure` | Pneumatic panel pressure | Number | bar |
| `Oil_temperature` | `oil_temperature` | Compressor oil temperature | Number | °C |
| `Motor_current` | `motor_current` | Electrical current drawn by the motor | Number | A |

The source also includes digital signals such as `COMP`, but these are deferred until their operational semantics are verified. Source units come from the dataset documentation; the CSV itself does not declare units on each row.

## 3. Data Quality Analysis

**Method:** Used Python's `csv.DictReader` to inspect the first **10,000 data rows** of the downloaded MetroPT-3 CSV. Missing values were checked for five selected fields (`timestamp`, `TP3`, `Oil_temperature`, `Motor_current`, `COMP`). Repeated timestamp strings and unparseable timestamps were counted, and finite numeric values were used to determine observed measurement ranges.

| Check | Observed result (10,000-row sample) |
| --- | --- |
| Data records analyzed | **10,000** |
| CSV columns | **17** (including an unnamed first column) |
| Missing `timestamp` values | **0** |
| Missing `TP3` values | **0** |
| Missing `Oil_temperature` values | **0** |
| Missing `Motor_current` values | **0** |
| Missing `COMP` values | **0** |
| Repeated timestamps | **0** |
| Invalid timestamps | **0** |
| `Oil_temperature` minimum | **≈ 31.975 °C** |
| `Oil_temperature` maximum | **≈ 64.075 °C** |
| `Motor_current` minimum | **≈ 0.03 A** |
| `Motor_current` maximum | **6.375 A** |

**Interpretation:** No missing values in the five checked columns, repeated timestamps, or invalid timestamps were observed in this sample. These results **do not establish** that the full 1,516,948-record dataset is free of such issues, nor do they verify every remaining field. The script does not yet count fully identical rows, invalid numeric strings separately, or conflicting records. The long decimal representations in the raw readings are expected floating-point artifacts; displayed measurements can be rounded for readability without changing the stored source values. The range estimates above describe only this sample and **are not operating-limit thresholds**.

**Duplicate interpretation rule:** A repeated timestamp alone is not necessarily a duplicate measurement. For the selected single equipment asset and metric, check timestamp and value, along with import provenance, when identifying an exact repeat. Flag conflicting values for review rather than silently overwriting them. Confirm uniqueness across a larger dataset before enforcing a database constraint.

## 4. Proposed Validation and Import Rules

| Condition | Initial behavior | Reason |
| --- | --- | --- |
| Missing or invalid timestamp | Reject CSV row; log row number and reason | Historical data needs a parseable time |
| Timestamp has no timezone | Preserve the source clock as an *unspecified-zone* timestamp; document the limitation | Do not invent UTC or a local offset |
| Missing one selected measurement | Import remaining valid measurements; record a warning | Keep usable data without fabricating values |
| All selected measurements missing | Reject row | Nothing useful to store |
| Nonempty but nonnumeric measurement, `NaN`, or infinity | Reject the affected row; log details | Prevent invalid numerical data from entering storage |
| Repeat of same equipment + metric + timestamp + value | Skip and count as duplicate | Make repeated imports idempotent |
| Same equipment + metric + timestamp with conflicting value | Flag as conflict; do not silently overwrite | Protect integrity and make ambiguity visible |
| Measurement outside expected operating range | Preserve valid numeric reading; optionally flag as abnormal | Unusual does not automatically mean invalid |
| Inconsistent or unsupported source unit | Convert only if a trusted mapping is explicitly defined; otherwise reject or flag | Avoid misleading measurements |
| Unexpected CSV column or arbitrary schema | Report unsupported schema | Only the selected MetroPT-3 mapping is supported initially |

**Import summary:** Report rows processed, measurements inserted, duplicates skipped, rejected rows, warnings, and errors. Store the source name, source URL/DOI, license, import timestamp, and selected file identifier or checksum when feasible.

## 5. Preliminary Functional Requirements

| ID | Requirement | Acceptance check |
| --- | --- | --- |
| FR-01 | The application shall import a CSV file conforming to the selected MetroPT-3 mapping. | A supported sample is accepted. |
| FR-02 | The importer shall validate required fields, formats, and supported units. | Invalid test rows are reported without crashing. |
| FR-03 | The importer shall normalize selected readings into an internal measurement format. | Each selected sensor maps to the expected metric and unit. |
| FR-04 | The application shall store valid measurements in PostgreSQL. | Imported data can be queried from the database. |
| FR-05 | The application shall prevent repeated imports from silently duplicating identical measurements. | A second import reports skipped duplicates. |
| FR-06 | The application shall expose REST endpoints for retrieving equipment measurements by metric and time range. | An HTTP request returns the expected records. |
| FR-07 | The application shall display historical measurement trends in a web dashboard. | A selected metric and date range render a chart. |
| FR-08 | The application shall flag readings that violate a documented threshold rule. | Known test readings produce the expected flags. |
| FR-09 | The application shall display an import result summary. | Users can review accepted, skipped, and rejected counts. |

**Terminology:** A threshold violation indicates a *rule-defined abnormal condition*, not a confirmed equipment failure.

## 6. Preliminary Nonfunctional Requirements

| ID | Requirement | Verification |
| --- | --- | --- |
| NFR-01 | The application shall have documented local setup and deployment steps. | Follow the instructions on a clean supported environment. |
| NFR-02 | Core parsing, validation, and alert logic shall have automated tests. | Run test suite and record results. |
| NFR-03 | The API shall reject malformed inputs and bound CSV upload size. | Negative tests for invalid input and oversized files. |
| NFR-04 | Data imports shall provide traceable results and avoid silent data loss. | Inspect import summaries, warnings, and error cases. |
| NFR-05 | The system shall support an initial 10,000-row dataset sample within a measurable import-time target defined after baseline testing. | Time a repeatable import run. |
| NFR-06 | The system shall be maintainable through separate CSV mapping, validation, persistence, and API responsibilities. | Verify component boundaries during code review. |

## 7. Proposed Internal Data Model

**Decision: use a measurement-oriented structure (Approach B), but support only three numeric MetroPT-3 metrics initially.** This avoids tying the database directly to CSV headers and permits new metrics later without adding one database column per sensor.

### Equipment
- `Id` (primary key)
- `Name` (e.g., `COMPRESSOR-001`)
- `Description`

### Measurement
- `Id` (primary key)
- `EquipmentId` (foreign key)
- `RecordedAt` (source timestamp, with timezone caveat above)
- `Metric` (e.g., `oil_temperature`)
- `Value` (finite numeric value)
- `Unit` (canonical unit, e.g., `°C`)
- `ImportBatchId` (foreign key)

Consider a uniqueness rule on `(EquipmentId, RecordedAt, Metric)` **only if** dataset inspection confirms that each source produces at most one reading per metric per timestamp. Log conflicts rather than overwrite. Index equipment, metric, and time to support historical queries.

### ImportBatch
- `Id` (primary key)
- `DatasetName`, `SourceReference`, `License`
- `ImportedAt`
- Counters for processed, inserted, skipped, rejected, and warning records

### Example normalized measurements

| Equipment | RecordedAt (source time) | Metric | Value | Unit |
| --- | --- | --- | ---: | --- |
| COMPRESSOR-001 | 2020-02-01 00:00:00 | pneumatic_panel_pressure | 9.358 | bar |
| COMPRESSOR-001 | 2020-02-01 00:00:00 | oil_temperature | 53.6 | °C |
| COMPRESSOR-001 | 2020-02-01 00:00:00 | motor_current | 0.04 | A |

**Tradeoff:** This model creates multiple measurement records per source row (about 30,000 measurements for 10,000 input rows when all three values are present). It is flexible for additional metric types but requires filtering and indexing for efficient queries. We will begin with a small sample and verify the design before importing the full dataset.

## 8. Open Questions and Risks

1. **Timezone:** The CSV timestamps lack an explicit offset. Confirm documentation before assigning an absolute timezone; until then, preserve the source clock.
2. **Data quality:** The 10,000-row sample showed no missing values in the five selected fields and no invalid or repeated timestamps. Assess the full dataset or additional samples before generalizing those findings; still test the importer with intentionally malformed records.
3. **Duplicate semantics:** Confirm whether `(equipment, metric, time)` is unique throughout the chosen data subset.
4. **Operational interpretation:** Avoid claiming detected threshold violations are actual equipment faults without validated labels or operational limits.
5. **Scope:** Implement one supported CSV schema and three numeric metrics first. No predictive maintenance, live PLC communication, or arbitrary CSV mapping is required.
6. **Large-file imports:** The initial workflow targets a 10,000-row sample; streaming/batching the complete dataset is an optional improvement if time permits.

## 9. Next Technical Milestone

Implement the initial ASP.NET Core solution and PostgreSQL model, then build a CSV import path for the selected sample and an API query that returns historical measurements. Write tests for missing timestamps, invalid numbers, repeated imports, and threshold logic as those features are introduced.

## Dataset Reference

Davari, N., Veloso, B., Ribeiro, R., & Gama, J. (2021). *MetroPT-3 Dataset* [Data set]. UCI Machine Learning Repository. https://doi.org/10.24432/C5VW3R
