using FactoryPulse.Api.Data;
using FactoryPulse.Api.DTOs;
using FactoryPulse.Api.Models;
using Microsoft.EntityFrameworkCore;

namespace FactoryPulse.Api.Services;

public sealed class MeasurementQueryService(FactoryPulseDbContext db, ThresholdEvaluationService thresholds)
{
    public async Task<MeasurementQueryResponse> QueryAsync(MeasurementQuery query,
        CancellationToken cancellationToken = default)
    {
        var items = await BuildQuery(db.Measurements.AsNoTracking(), query).ToListAsync(cancellationToken);
        return thresholds.EvaluatePage(CreatePage(items, query));
    }

    // Compose filters before pagination so PostgreSQL performs the work.
    public static IQueryable<MeasurementResponse> BuildQuery(IQueryable<Measurement> source,
        MeasurementQuery query)
    {
        if (query.EquipmentId is { } equipmentId)
            source = source.Where(x => x.EquipmentId == equipmentId);
        if (query.Metric is { } metric)
            source = source.Where(x => x.MetricKey == metric);
        if (query.From is { } from)
            source = source.Where(x => x.RecordedAt >= from);
        if (query.To is { } to)
            source = source.Where(x => x.RecordedAt <= to);

        return source.OrderBy(x => x.RecordedAt).ThenBy(x => x.Id)
            .Skip(query.Offset).Take(query.Limit + 1)
            .Select(x => new MeasurementResponse(x.Id, x.EquipmentId, x.RecordedAt,
                x.MetricKey, x.Value, x.Unit));
    }

    // Fetch one extra record to determine whether another page exists without a full count.
    public static MeasurementQueryResponse CreatePage(List<MeasurementResponse> items, MeasurementQuery query)
    {
        var hasMore = items.Count > query.Limit;
        if (hasMore) items.RemoveAt(items.Count - 1);
        return new(query.Limit, query.Offset, items.Count, hasMore, items);
    }
}
