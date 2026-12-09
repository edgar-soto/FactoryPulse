using FactoryPulse.Api.DTOs;
using FactoryPulse.Api.Services;
using Microsoft.AspNetCore.Mvc;

namespace FactoryPulse.Api.Controllers;

[ApiController]
[Route("api/measurements")]
public sealed class MeasurementsController(MeasurementQueryService service) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> Get([FromQuery] MeasurementQueryRequest request,
        CancellationToken cancellationToken)
    {
        // Model binding can turn empty strings into null; reject explicitly empty or repeated filters.
        foreach (var key in new[] { "equipmentId", "metric", "from", "to", "limit", "offset" })
        {
            if (Request.Query.TryGetValue(key, out var values) &&
                (values.Count != 1 || string.IsNullOrWhiteSpace(values[0])))
                return BadRequest(new { error = $"Provide exactly one nonempty value for {key}." });
        }

        try
        {
            var query = MeasurementQueryValidator.Validate(request);
            return Ok(await service.QueryAsync(query, cancellationToken));
        }
        catch (MeasurementQueryException ex)
        {
            return BadRequest(new { error = ex.Message });
        }
    }
}
