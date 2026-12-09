using FactoryPulse.Api.Data;
using FactoryPulse.Api.DTOs;
using FactoryPulse.Api.Models;
using FactoryPulse.Api.Services;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace FactoryPulse.Tests;

public sealed class MeasurementQueryTests
{
    private static MeasurementQuery Validate(MeasurementQueryRequest request) =>
        MeasurementQueryValidator.Validate(request);

    [Fact]
    public void DefaultRequestUsesBoundedPage()
    {
        var query = Validate(new());
        Assert.Equal(100, query.Limit);
        Assert.Equal(0, query.Offset);
        Assert.Null(query.EquipmentId);
        Assert.Null(query.Metric);
        Assert.Null(query.From);
        Assert.Null(query.To);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(1001)]
    public void RejectsInvalidLimit(int limit) =>
        Assert.Throws<MeasurementQueryException>(() => Validate(new() { Limit = limit }));

    [Theory]
    [InlineData(-1)]
    [InlineData(1000001)]
    public void RejectsInvalidOffset(int offset) =>
        Assert.Throws<MeasurementQueryException>(() => Validate(new() { Offset = offset }));

    [Fact]
    public void AcceptsMaximumLimitAndOffset()
    {
        var query = Validate(new() { Limit = 1000, Offset = 1000000 });
        Assert.Equal(1000, query.Limit);
        Assert.Equal(1000000, query.Offset);
    }

    [Theory]
    [InlineData("oil_temperature")]
    [InlineData("motor_current")]
    [InlineData("pneumatic_panel_pressure")]
    public void AcceptsSupportedMetrics(string metric) =>
        Assert.Equal(metric, Validate(new() { Metric = metric }).Metric);

    [Fact]
    public void RejectsUnsupportedMetric() =>
        Assert.Throws<MeasurementQueryException>(() => Validate(new() { Metric = "unknown" }));

    [Fact]
    public void RejectsOverlongEquipmentIdentifier() =>
        Assert.Throws<MeasurementQueryException>(() => Validate(new() { EquipmentId = new string('x', 81) }));

    [Theory]
    [InlineData("not-a-date")]
    [InlineData("2020-02-30T00:00:00")]
    [InlineData("2020-02-01T00:00:00Z")]
    [InlineData("2020-02-01T00:00:00+01:00")]
    public void RejectsInvalidOrZonedTimestamp(string timestamp) =>
        Assert.Throws<MeasurementQueryException>(() => Validate(new() { From = timestamp }));

    [Fact]
    public void PreservesSourceClockAndAllowsEqualBounds()
    {
        var query = Validate(new() { From = "2020-02-01T00:00:00.123456", To = "2020-02-01T00:00:00.123456" });
        Assert.Equal(DateTimeKind.Unspecified, query.From!.Value.Kind);
        Assert.Equal(query.From, query.To);
        Assert.Equal(1234560L, query.From.Value.Ticks % TimeSpan.TicksPerSecond);
    }

    [Fact]
    public void RejectsReversedInterval() =>
        Assert.Throws<MeasurementQueryException>(() => Validate(new()
        { From = "2020-02-02T00:00:00", To = "2020-02-01T00:00:00" }));

    [Fact]
    public void FiltersEquipmentMetricAndInclusiveInterval()
    {
        var query = Validate(new() { EquipmentId = "A", Metric = "oil_temperature",
            From = "2020-02-01T00:00:10", To = "2020-02-01T00:00:20" });
        var items = MeasurementQueryService.BuildQuery(Sample(), query).ToList();
        Assert.Equal(new long[] { 2, 3 }, items.Select(x => x.Id).ToArray());
        Assert.All(items, x => Assert.Equal("°C", x.Unit));
    }

    [Fact]
    public void PaginatesWithStableOrderingAndHasMore()
    {
        var first = Validate(new() { Limit = 2 });
        var second = Validate(new() { Limit = 2, Offset = 2 });
        var firstPage = MeasurementQueryService.CreatePage(
            MeasurementQueryService.BuildQuery(Sample(), first).ToList(), first);
        var secondPage = MeasurementQueryService.CreatePage(
            MeasurementQueryService.BuildQuery(Sample(), second).ToList(), second);
        Assert.Equal(new long[] { 1, 2 }, firstPage.Items.Select(x => x.Id).ToArray());
        Assert.Equal(new long[] { 4, 5 }, secondPage.Items.Select(x => x.Id).ToArray());
        Assert.Equal(2, firstPage.Count);
        Assert.True(firstPage.HasMore);
        Assert.Equal(2, secondPage.Offset);
        Assert.True(secondPage.HasMore);
    }

    [Fact]
    public void LastPageReportsNoMoreRecords()
    {
        var query = Validate(new() { Limit = 2, Offset = 4 });
        var page = MeasurementQueryService.CreatePage(
            MeasurementQueryService.BuildQuery(Sample(), query).ToList(), query);
        Assert.Equal(new long[] { 3, 6 }, page.Items.Select(x => x.Id).ToArray());
        Assert.False(page.HasMore);
    }

    [Fact]
    public void UnknownEquipmentReturnsEmptyPage()
    {
        var query = Validate(new() { EquipmentId = "not-found" });
        var page = MeasurementQueryService.CreatePage(
            MeasurementQueryService.BuildQuery(Sample(), query).ToList(), query);
        Assert.Empty(page.Items);
        Assert.Equal(0, page.Count);
        Assert.False(page.HasMore);
    }

    [Fact]
    public void NpgsqlTranslatesFilteredPaginatedQueryWithoutConnecting()
    {
        var options = new DbContextOptionsBuilder<FactoryPulseDbContext>()
            .UseNpgsql("Host=localhost;Database=translation_test;Username=test")
            .Options;
        using var db = new FactoryPulseDbContext(options);
        var query = Validate(new() { EquipmentId = "A", Metric = "oil_temperature",
            From = "2020-02-01T00:00:10", To = "2020-02-01T00:00:20", Limit = 2, Offset = 1 });
        var sql = MeasurementQueryService.BuildQuery(db.Measurements.AsNoTracking(), query).ToQueryString();
        Assert.Contains("WHERE", sql);
        Assert.Contains("ORDER BY", sql);
        Assert.Contains("LIMIT", sql);
        Assert.Contains("OFFSET", sql);
    }

    private static IQueryable<Measurement> Sample() => new[]
    {
        Reading(6, "A", "oil_temperature", 30), Reading(5, "B", "oil_temperature", 10),
        Reading(3, "A", "oil_temperature", 20), Reading(4, "A", "motor_current", 10),
        Reading(2, "A", "oil_temperature", 10), Reading(1, "A", "oil_temperature", 0)
    }.AsQueryable();

    private static Measurement Reading(long id, string equipment, string metric, int seconds) => new()
    {
        Id = id, EquipmentId = equipment, MetricKey = metric,
        RecordedAt = new DateTime(2020, 2, 1).AddSeconds(seconds),
        Value = id, Unit = metric == "motor_current" ? "A" : "°C"
    };
}
