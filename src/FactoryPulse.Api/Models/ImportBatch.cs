namespace FactoryPulse.Api.Models;

public sealed class ImportBatch
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string DatasetName { get; set; } = "MetroPT-3";
    public string SourceReference { get; set; } = "https://doi.org/10.24432/C5VW3R";
    public string License { get; set; } = "CC BY 4.0";
    public string MappingVersion { get; set; } = "metropt3-v1";
    public string FileName { get; set; } = string.Empty;
    public string Sha256 { get; set; } = string.Empty;
    public DateTimeOffset ImportedAtUtc { get; set; } = DateTimeOffset.UtcNow;
    public int RowsProcessed { get; set; }
    public int AcceptedRows { get; set; }
    public int RejectedRows { get; set; }
    public int WarningRows { get; set; }
    public int InsertedMeasurements { get; set; }
    public int DuplicateMeasurements { get; set; }
    public int ConflictingMeasurements { get; set; }
    public int MissingMeasurements { get; set; }
    public int RejectedMeasurements { get; set; }
    public int DiagnosticCount { get; set; }
    public string DiagnosticsJson { get; set; } = "[]";
}
