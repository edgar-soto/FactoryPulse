using System.Data;
using System.Diagnostics;
using System.Security.Cryptography;
using System.Text.Json;
using FactoryPulse.Api.Data;
using FactoryPulse.Api.Models;
using Microsoft.EntityFrameworkCore;

namespace FactoryPulse.Api.Services;

public sealed record ImportResult(ImportBatch Batch, IReadOnlyList<ImportDiagnostic> Diagnostics,
    bool DiagnosticsTruncated, long ElapsedMilliseconds);

public sealed class MetroPtImportService(FactoryPulseDbContext db)
{
    public async Task<ImportResult> ImportAsync(Stream source, string fileName, CancellationToken cancellationToken)
    {
        var watch = Stopwatch.StartNew();
        // Bound actual bytes as well as the HTTP upload metadata.
        using var buffer = new MemoryStream();
        var block = new byte[81920];
        int bytes;
        while ((bytes = await source.ReadAsync(block.AsMemory(), cancellationToken)) != 0)
        {
            if (buffer.Length + bytes > MetroPtCsvParser.MaxFileBytes)
                throw new CsvImportException("CSV exceeds the 20 MB file-size limit.");
            await buffer.WriteAsync(block.AsMemory(0, bytes), cancellationToken);
        }
        buffer.Position = 0;
        var hash = Convert.ToHexString(SHA256.HashData(buffer)).ToLowerInvariant();
        buffer.Position = 0;
        // Parse the entire bounded input before starting any database writes.
        var parsed = MetroPtCsvParser.Parse(buffer, cancellationToken);
        var safeName = Path.GetFileName(fileName.Replace('\\', '/'));
        var batch = new ImportBatch
        {
            FileName = safeName.Length <= 255 ? safeName : safeName[..255],
            Sha256 = hash,
            RowsProcessed = parsed.RowsProcessed,
            AcceptedRows = parsed.AcceptedRows,
            RejectedRows = parsed.RejectedRows,
            WarningRows = parsed.WarningRows,
            MissingMeasurements = parsed.MissingMeasurements,
            RejectedMeasurements = parsed.RejectedMeasurements
        };
        // A concurrent conflicting import must fail atomically, not overwrite prior data.
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);
        var id = MetroPtCsvParser.EquipmentId;
        var equipment = await db.Equipment.FindAsync(new object[] { id }, cancellationToken);
        if (parsed.Readings.Count > 0 && equipment is null)
        {
            db.Equipment.Add(new Equipment { Id = id, Name = "MetroPT-3 air compressor",
                Description = "Historical air production unit data; not a live feed." });
        }
        var existing = new Dictionary<(DateTime, string), (double Value, string Unit)>();
        if (parsed.Readings.Count > 0)
        {
            var start = parsed.Readings.Min(x => x.RecordedAt);
            var end = parsed.Readings.Max(x => x.RecordedAt);
            var timestamps = parsed.Readings.Select(x => x.RecordedAt).Distinct().ToArray();
            var stored = await db.Measurements.AsNoTracking()
                .Where(x => x.EquipmentId == id && x.RecordedAt >= start && x.RecordedAt <= end
                    && timestamps.Contains(x.RecordedAt))
                .Select(x => new { x.RecordedAt, x.MetricKey, x.Value, x.Unit })
                .ToListAsync(cancellationToken);
            foreach (var x in stored) existing.Add((x.RecordedAt, x.MetricKey), (x.Value, x.Unit));
        }
        db.ImportBatches.Add(batch);
        foreach (var reading in parsed.Readings)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var key = (reading.RecordedAt, reading.MetricKey);
            if (existing.TryGetValue(key, out var old))
            {
                if (old.Value == reading.Value && old.Unit == reading.Unit) batch.DuplicateMeasurements++;
                else
                {
                    batch.ConflictingMeasurements++;
                    parsed.AddDiagnostic(new(reading.Row, "conflict", "Existing value retained; incoming value not stored.",
                        reading.MetricKey, old.Value, reading.Value));
                }
                continue;
            }
            db.Measurements.Add(new Measurement { EquipmentId = id, RecordedAt = reading.RecordedAt,
                MetricKey = reading.MetricKey, Value = reading.Value, Unit = reading.Unit, ImportBatch = batch });
            existing.Add(key, (reading.Value, reading.Unit));
            batch.InsertedMeasurements++;
        }
        batch.DiagnosticCount = parsed.DiagnosticCount;
        batch.DiagnosticsJson = JsonSerializer.Serialize(parsed.Diagnostics);
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return new(batch, parsed.Diagnostics, parsed.DiagnosticCount > parsed.Diagnostics.Count, watch.ElapsedMilliseconds);
    }
}
