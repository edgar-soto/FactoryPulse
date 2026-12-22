namespace FactoryPulse.Web.Services;

// DTOs describe the existing JSON contract, without referencing the API or database project.
public sealed record Measurement(long Id, string EquipmentId, DateTime RecordedAt,
    string MetricKey, double Value, string Unit, string Condition, double? UpperThreshold);

public sealed record MeasurementPage(int Limit, int Offset, int Count, bool HasMore,
    IReadOnlyList<Measurement> Items);

public sealed record ImportDiagnostic(int Row, string Code, string Message, string? Metric,
    double? ExistingValue, double? IncomingValue);

public sealed record ImportSummary(Guid Id, string DatasetName, string SourceReference,
    string License, string MappingVersion, string FileName, string Sha256,
    DateTimeOffset ImportedAtUtc, int RowsProcessed, int AcceptedRows, int RejectedRows,
    int WarningRows, int InsertedMeasurements, int DuplicateMeasurements,
    int ConflictingMeasurements, int MissingMeasurements, int RejectedMeasurements,
    int DiagnosticCount, IReadOnlyList<ImportDiagnostic> Diagnostics, bool DiagnosticsTruncated,
    long ElapsedMilliseconds);
