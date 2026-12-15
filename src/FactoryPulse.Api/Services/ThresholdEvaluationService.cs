using FactoryPulse.Api.DTOs;

namespace FactoryPulse.Api.Services;

// Demonstration threshold only; not an equipment safety limit or diagnosis.
public sealed class ThresholdEvaluationService
{
    private readonly double upperLimit;

    public ThresholdEvaluationService(double upperLimit)
    {
        if (!double.IsFinite(upperLimit))
            throw new ArgumentOutOfRangeException(nameof(upperLimit), "Threshold must be finite.");
        this.upperLimit = upperLimit;
    }

    public MeasurementResponse Evaluate(MeasurementResponse measurement)
    {
        if (measurement.MetricKey != "oil_temperature" || measurement.Unit != "°C" ||
            !double.IsFinite(measurement.Value))
            return measurement with { Condition = "not_evaluated", UpperThreshold = null };

        return measurement with
        {
            Condition = measurement.Value > upperLimit ? "above_threshold" : "within_threshold",
            UpperThreshold = upperLimit
        };
    }

    // Evaluate only the returned page, after database filtering and pagination.
    public MeasurementQueryResponse EvaluatePage(MeasurementQueryResponse page) =>
        page with { Items = page.Items.Select(Evaluate).ToArray() };
}
