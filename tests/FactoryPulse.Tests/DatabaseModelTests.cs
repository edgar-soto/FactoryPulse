using FactoryPulse.Api.Data;
using FactoryPulse.Api.Models;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace FactoryPulse.Tests;

public sealed class DatabaseModelTests
{
    private static FactoryPulseDbContext CreateContext() => new(
        new DbContextOptionsBuilder<FactoryPulseDbContext>()
            .UseNpgsql("Host=localhost;Database=unused_model_test;Username=unused;Password=unused")
            .Options);

    [Fact]
    public void MeasurementIdentityHasUniqueIndex()
    {
        using var context = CreateContext();
        var entity = context.Model.FindEntityType(typeof(Measurement))!;
        Assert.Contains(entity.GetIndexes(), i => i.IsUnique &&
            i.Properties.Select(p => p.Name).SequenceEqual(new[] { "EquipmentId", "MetricKey", "RecordedAt" }));
    }

    [Fact]
    public void RecordedAtUsesTimestampWithoutTimeZone()
    {
        using var context = CreateContext();
        var property = context.Model.FindEntityType(typeof(Measurement))!.FindProperty(nameof(Measurement.RecordedAt))!;
        Assert.Equal("timestamp without time zone", property.GetColumnType());
    }
}
