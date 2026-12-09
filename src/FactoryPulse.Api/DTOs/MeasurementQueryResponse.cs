namespace FactoryPulse.Api.DTOs;

public sealed record MeasurementQueryResponse(int Limit, int Offset, int Count,
    bool HasMore, IReadOnlyList<MeasurementResponse> Items);
