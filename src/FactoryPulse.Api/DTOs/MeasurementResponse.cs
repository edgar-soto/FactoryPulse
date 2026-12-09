namespace FactoryPulse.Api.DTOs;

public sealed record MeasurementResponse(long Id, string EquipmentId, DateTime RecordedAt,
    string MetricKey, double Value, string Unit);
