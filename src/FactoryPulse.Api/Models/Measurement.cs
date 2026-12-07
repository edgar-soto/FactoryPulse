namespace FactoryPulse.Api.Models;

public sealed class Measurement
{
    public long Id { get; set; }
    public string EquipmentId { get; set; } = string.Empty;
    public Equipment Equipment { get; set; } = null!;
    // Source clock; deliberately no timezone conversion.
    public DateTime RecordedAt { get; set; }
    public string MetricKey { get; set; } = string.Empty;
    public double Value { get; set; }
    public string Unit { get; set; } = string.Empty;
}
