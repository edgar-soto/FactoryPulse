using System.Globalization;
using System.Text;
using Microsoft.VisualBasic.FileIO;

namespace FactoryPulse.Api.Services;

public sealed record ImportDiagnostic(int Row, string Code, string Message,
    string? Metric = null, double? ExistingValue = null, double? IncomingValue = null);
public sealed record NormalizedReading(int Row, DateTime RecordedAt, string MetricKey, double Value, string Unit);
public sealed class CsvImportException(string message) : Exception(message) { }

public sealed class ParsedImport
{
    public int RowsProcessed { get; internal set; }
    public int AcceptedRows { get; internal set; }
    public int RejectedRows { get; internal set; }
    public int WarningRows { get; internal set; }
    public int MissingMeasurements { get; internal set; }
    public int RejectedMeasurements => RejectedRows * 3;
    public List<NormalizedReading> Readings { get; } = [];
    public List<ImportDiagnostic> Diagnostics { get; } = [];
    public int DiagnosticCount { get; private set; }
    public void AddDiagnostic(ImportDiagnostic diagnostic)
    {
        DiagnosticCount++;
        if (Diagnostics.Count < 100) Diagnostics.Add(diagnostic);
    }
}

public static class MetroPtCsvParser
{
    public const int MaxRows = 10_000;
    public const int MaxFileBytes = 20_000_000;
    public const int MaxRequestBytes = 21_000_000;
    public const string EquipmentId = "COMPRESSOR-001";
    private static readonly string[] Header = ["", "timestamp", "TP2", "TP3", "H1", "DV_pressure",
        "Reservoirs", "Oil_temperature", "Motor_current", "COMP", "DV_eletric", "Towers", "MPG",
        "LPS", "Pressure_switch", "Oil_level", "Caudal_impulses"];
    private static readonly (int Index, string Key, string Unit)[] Metrics =
    [ (3, "pneumatic_panel_pressure", "bar"), (7, "oil_temperature", "°C"), (8, "motor_current", "A") ];
    private static readonly string[] TimestampFormats = ["yyyy-MM-dd HH:mm:ss", "yyyy-MM-dd HH:mm:ss.FFFFFF",
        "yyyy-MM-dd'T'HH:mm:ss", "yyyy-MM-dd'T'HH:mm:ss.FFFFFF"];

    public static ParsedImport Parse(Stream stream, CancellationToken cancellationToken = default)
    {
        try
        {
            using var parser = new TextFieldParser(stream, new UTF8Encoding(false, true), false, true)
            {
                TextFieldType = FieldType.Delimited,
                HasFieldsEnclosedInQuotes = true,
                TrimWhiteSpace = false
            };
            parser.SetDelimiters(",");
            var header = parser.ReadFields();
            if (header is not null && header.Length > 0) header[0] = header[0].TrimStart('\uFEFF');
            if (header is null || !header.SequenceEqual(Header, StringComparer.Ordinal))
                throw new CsvImportException("Unsupported CSV header. Use the original MetroPT-3 column layout.");

            var result = new ParsedImport();
            while (!parser.EndOfData)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var fields = parser.ReadFields();
                if (fields is null) break;
                if (++result.RowsProcessed > MaxRows)
                    throw new CsvImportException("CSV exceeds the 10,000 data-row limit. No records were persisted.");
                var row = result.RowsProcessed;
                if (fields.Length != Header.Length)
                {
                    Reject(result, row, "invalid_column_count", "Record does not have the expected number of columns.");
                    continue;
                }
                if (!DateTime.TryParseExact(fields[1].Trim(), TimestampFormats, CultureInfo.InvariantCulture,
                        DateTimeStyles.None, out var recordedAt))
                {
                    Reject(result, row, "invalid_timestamp", "Missing or invalid source timestamp (timezone offsets are not accepted).");
                    continue;
                }
                recordedAt = DateTime.SpecifyKind(recordedAt, DateTimeKind.Unspecified);
                var readings = new List<NormalizedReading>(3);
                bool invalid = false;
                foreach (var metric in Metrics)
                {
                    var raw = fields[metric.Index].Trim();
                    if (raw.Length == 0) continue;
                    if (!double.TryParse(raw, NumberStyles.Float, CultureInfo.InvariantCulture, out var value)
                        || !double.IsFinite(value))
                    {
                        Reject(result, row, "invalid_number", $"Invalid finite numeric value for {metric.Key}.");
                        invalid = true;
                        break;
                    }
                    readings.Add(new(row, recordedAt, metric.Key, value, metric.Unit));
                }
                if (invalid) continue;
                if (readings.Count == 0)
                {
                    Reject(result, row, "missing_measurements", "All three selected readings are missing.");
                    continue;
                }
                result.AcceptedRows++;
                result.Readings.AddRange(readings);
                if (readings.Count < 3)
                {
                    result.WarningRows++;
                    result.MissingMeasurements += 3 - readings.Count;
                    result.AddDiagnostic(new(row, "partial_row", "Missing selected readings were not fabricated."));
                }
            }
            if (result.RowsProcessed == 0) throw new CsvImportException("The CSV contains no data records.");
            return result;
        }
        catch (MalformedLineException)
        {
            throw new CsvImportException("Malformed CSV quoting or structure. No records were persisted.");
        }
        catch (DecoderFallbackException)
        {
            throw new CsvImportException("CSV must use UTF-8 encoding.");
        }
    }

    private static void Reject(ParsedImport result, int row, string code, string message)
    {
        result.RejectedRows++;
        result.AddDiagnostic(new(row, code, message));
    }
}
