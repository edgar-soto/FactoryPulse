using FactoryPulse.Api.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace FactoryPulse.Api.Controllers;

[ApiController]
[Route("api/imports")]
public sealed class ImportsController(MetroPtImportService importer) : ControllerBase
{
    [HttpPost]
    [Consumes("multipart/form-data")]
    [RequestSizeLimit(MetroPtCsvParser.MaxRequestBytes)]
    [RequestFormLimits(MultipartBodyLengthLimit = MetroPtCsvParser.MaxRequestBytes)]
    public async Task<IActionResult> Import([FromForm] IFormFile file, CancellationToken cancellationToken)
    {
        if (file.Length == 0) return BadRequest(new { error = "Select a nonempty CSV file." });
        if (file.Length > MetroPtCsvParser.MaxFileBytes)
            return StatusCode(413, new { error = "CSV exceeds the 20 MB file-size limit." });
        if (!string.Equals(Path.GetExtension(file.FileName), ".csv", StringComparison.OrdinalIgnoreCase))
            return BadRequest(new { error = "Only CSV files are supported." });
        try
        {
            await using var stream = file.OpenReadStream();
            var result = await importer.ImportAsync(stream, file.FileName, cancellationToken);
            var b = result.Batch;
            return Ok(new { b.Id, b.DatasetName, b.SourceReference, b.License, b.MappingVersion, b.FileName,
                b.Sha256, b.ImportedAtUtc, b.RowsProcessed, b.AcceptedRows, b.RejectedRows, b.WarningRows,
                b.InsertedMeasurements, b.DuplicateMeasurements, b.ConflictingMeasurements,
                b.MissingMeasurements, b.RejectedMeasurements, b.DiagnosticCount, result.Diagnostics,
                result.DiagnosticsTruncated, result.ElapsedMilliseconds });
        }
        catch (CsvImportException ex) { return BadRequest(new { error = ex.Message }); }
        catch (PostgresException ex) when (IsConcurrentConflict(ex))
        { return Conflict(new { error = "Concurrent import conflict. Retry the file after the other import finishes." }); }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException pg && IsConcurrentConflict(pg))
        { return Conflict(new { error = "Concurrent import conflict. Retry the file after the other import finishes." }); }
    }

    private static bool IsConcurrentConflict(PostgresException ex) => ex.SqlState is "40001" or "23505" or "40P01";
}
