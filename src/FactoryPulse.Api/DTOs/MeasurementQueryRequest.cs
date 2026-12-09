namespace FactoryPulse.Api.DTOs;

public sealed class MeasurementQueryRequest
{
    public string? EquipmentId { get; set; }
    public string? Metric { get; set; }
    public string? From { get; set; }
    public string? To { get; set; }
    public int Limit { get; set; } = 100;
    public int Offset { get; set; }
}

public sealed record MeasurementQuery(string? EquipmentId, string? Metric,
    DateTime? From, DateTime? To, int Limit, int Offset);
