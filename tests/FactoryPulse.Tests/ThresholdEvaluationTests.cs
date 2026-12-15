using FactoryPulse.Api.DTOs;
using FactoryPulse.Api.Services;
using Xunit;

namespace FactoryPulse.Tests;

public sealed class ThresholdEvaluationTests
{
    private static MeasurementResponse Reading(double value, string metric = "oil_temperature",
        string unit = "°C") => new(1, "COMPRESSOR-001", new DateTime(2020, 2, 1), metric, value, unit);

    [Theory]
    [InlineData(59.9, "within_threshold")]
    [InlineData(60.0, "within_threshold")]
    [InlineData(60.1, "above_threshold")]
    [InlineData(65.0, "above_threshold")]
    public void EvaluatesTemperatureBoundary(double value, string expectedCondition)
    {
        var result = new ThresholdEvaluationService(60).Evaluate(Reading(value));
        Assert.Equal(expectedCondition, result.Condition);
        Assert.Equal<double?>(60, result.UpperThreshold);
    }

    [Theory]
    [InlineData("motor_current", "A")]
    [InlineData("pneumatic_panel_pressure", "bar")]
    [InlineData("oil_temperature", "A")]
    public void DoesNotEvaluateUnsupportedMetricOrUnit(string metric, string unit)
    {
        var result = new ThresholdEvaluationService(60).Evaluate(Reading(65, metric, unit));
        Assert.Equal("not_evaluated", result.Condition);
        Assert.Null(result.UpperThreshold);
    }

    [Theory]
    [InlineData(double.NaN)]
    [InlineData(double.PositiveInfinity)]
    [InlineData(double.NegativeInfinity)]
    public void DoesNotEvaluateNonfiniteReading(double value)
    {
        var result = new ThresholdEvaluationService(60).Evaluate(Reading(value));
        Assert.Equal("not_evaluated", result.Condition);
        Assert.Null(result.UpperThreshold);
    }

    [Theory]
    [InlineData(double.NaN)]
    [InlineData(double.PositiveInfinity)]
    [InlineData(double.NegativeInfinity)]
    public void RejectsNonfiniteThreshold(double value) =>
        Assert.Throws<ArgumentOutOfRangeException>(() => new ThresholdEvaluationService(value));

    [Fact]
    public void UsesConfiguredLimit()
    {
        var result = new ThresholdEvaluationService(70).Evaluate(Reading(65));
        Assert.Equal("within_threshold", result.Condition);
        Assert.Equal<double?>(70, result.UpperThreshold);
    }

    [Fact]
    public void PreservesOriginalMeasurement()
    {
        var original = Reading(65);
        var result = new ThresholdEvaluationService(60).Evaluate(original);
        Assert.Equal(original, result with { Condition = "not_evaluated", UpperThreshold = null });
        Assert.Equal("not_evaluated", original.Condition);
        Assert.Null(original.UpperThreshold);
        Assert.NotSame(original, result);
    }

    [Fact]
    public void ClearsStaleEvaluationForUnsupportedReading()
    {
        var original = Reading(65, "motor_current", "A") with
            { Condition = "above_threshold", UpperThreshold = 60 };
        var result = new ThresholdEvaluationService(60).Evaluate(original);
        Assert.Equal("not_evaluated", result.Condition);
        Assert.Null(result.UpperThreshold);
    }

    [Fact]
    public void EvaluatesPageWithoutChangingMetadataOrOrder()
    {
        var first = Reading(59);
        var second = Reading(61) with { Id = 2 };
        var page = new MeasurementQueryResponse(2, 4, 2, true, new[] { first, second });
        var result = new ThresholdEvaluationService(60).EvaluatePage(page);
        Assert.Equal(page.Limit, result.Limit);
        Assert.Equal(page.Offset, result.Offset);
        Assert.Equal(page.Count, result.Count);
        Assert.Equal(page.HasMore, result.HasMore);
        Assert.Equal(new long[] { 1, 2 }, result.Items.Select(x => x.Id).ToArray());
        Assert.Equal(new[] { "within_threshold", "above_threshold" }, result.Items.Select(x => x.Condition).ToArray());
        Assert.All(page.Items, item => Assert.Equal("not_evaluated", item.Condition));
    }

    [Fact]
    public void PreservesEmptyPage()
    {
        var page = new MeasurementQueryResponse(100, 0, 0, false, Array.Empty<MeasurementResponse>());
        var result = new ThresholdEvaluationService(60).EvaluatePage(page);
        Assert.Empty(result.Items);
        Assert.Equal(0, result.Count);
        Assert.False(result.HasMore);
    }
}
