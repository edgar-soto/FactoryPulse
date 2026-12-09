using System.Globalization;
using FactoryPulse.Api.DTOs;

namespace FactoryPulse.Api.Services;

public sealed class MeasurementQueryException(string message) : Exception(message) { }

public static class MeasurementQueryValidator
{
    public const int MaxLimit = 1_000;
    public const int MaxOffset = 1_000_000;
    private static readonly string[] TimestampFormats =
        ["yyyy-MM-dd'T'HH:mm:ss", "yyyy-MM-dd'T'HH:mm:ss.FFFFFF"];

    public static MeasurementQuery Validate(MeasurementQueryRequest request)
    {
        if (request.Limit is < 1 or > MaxLimit)
            throw new MeasurementQueryException("Limit must be between 1 and 1000.");
        if (request.Offset is < 0 or > MaxOffset)
            throw new MeasurementQueryException("Offset must be between 0 and 1000000.");
        if (request.EquipmentId is { } equipment &&
            (string.IsNullOrWhiteSpace(equipment) || equipment.Length > 80))
            throw new MeasurementQueryException("Equipment identifier must contain 1 to 80 characters.");
        if (request.Metric is not null && request.Metric is not
            ("pneumatic_panel_pressure" or "oil_temperature" or "motor_current"))
            throw new MeasurementQueryException("Unsupported metric. Use pneumatic_panel_pressure, oil_temperature or motor_current.");

        var from = ParseTimestamp(request.From, "from");
        var to = ParseTimestamp(request.To, "to");
        if (from.HasValue && to.HasValue && from.Value > to.Value)
            throw new MeasurementQueryException("From must be earlier than or equal to to.");

        return new(request.EquipmentId, request.Metric, from, to, request.Limit, request.Offset);
    }

    private static DateTime? ParseTimestamp(string? raw, string parameter)
    {
        if (raw is null) return null;
        if (!DateTime.TryParseExact(raw, TimestampFormats, CultureInfo.InvariantCulture,
                DateTimeStyles.None, out var timestamp))
            throw new MeasurementQueryException($"Invalid {parameter} timestamp. Use yyyy-MM-ddTHH:mm:ss with optional fractional seconds and no timezone.");
        return DateTime.SpecifyKind(timestamp, DateTimeKind.Unspecified);
    }
}
