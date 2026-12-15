# Threshold evaluation

Historical retrieval now includes derived `condition` and `upperThreshold` fields for each returned measurement. The default configured demonstration limit is 60 °C for `oil_temperature` in `°C`. This is not a manufacturer operating limit, safety alarm, or fault diagnosis.

| Input | Condition | upperThreshold |
| --- | --- | --- |
| Finite oil temperature at or below the configured limit | `within_threshold` | Configured limit |
| Finite oil temperature above the configured limit | `above_threshold` | Configured limit |
| Other metric, mismatched unit or nonfinite reading | `not_evaluated` | null |

The service is stateless and receives the limit at application startup. A missing or nonfinite threshold prevents startup. Change `Thresholds:OilTemperatureUpperLimit` in configuration and restart to change the limit. Flags are calculated on the returned page after database filtering and pagination, not persisted. Changing the limit changes evaluation of historical readings, not the readings themselves. No schema change is required. Nonfinite readings are already rejected at ingestion; the evaluator's defensive check does not change JSON serialization rules for nonfinite numeric values.

## Verification

Run the existing automated test suite and the threshold boundary tests using `dotnet test FactoryPulse.slnx --configuration Release`. With the API running locally and the original sample already imported, run:

```bash
python3 scripts/verify_measurement_api.py
python3 scripts/verify_threshold_api.py
```

The second script checks all 10,000 oil temperature readings, plus three readings for each unconfigured metric, and displays real examples of the derived conditions. It assumes a stable original sample and the default limit unless `--limit` is provided. Equality and nonfinite inputs are verified by unit tests, not inferred from historical data. Neither script changes stored measurements. External access remains out of scope pending security controls.
