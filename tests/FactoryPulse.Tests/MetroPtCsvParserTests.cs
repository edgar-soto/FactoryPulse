using System.Text;
using FactoryPulse.Api.Services;
using Xunit;

namespace FactoryPulse.Tests;

public sealed class MetroPtCsvParserTests
{
    private const string Header = ",timestamp,TP2,TP3,H1,DV_pressure,Reservoirs,Oil_temperature,Motor_current,COMP,DV_eletric,Towers,MPG,LPS,Pressure_switch,Oil_level,Caudal_impulses\n";
    private static string Row(string time = "2020-02-01 00:00:00", string pressure = "9.358",
        string oil = "53.6", string current = "0.04") => $"0,{time},0,{pressure},0,0,0,{oil},{current},0,0,0,0,0,0,0,0\n";
    private static ParsedImport Parse(string text)
    {
        using var stream = new MemoryStream(Encoding.UTF8.GetBytes(text));
        return MetroPtCsvParser.Parse(stream);
    }

    [Fact]
    public void CompleteRecordProducesThreeMappedReadings()
    {
        var result = Parse(Header + Row());
        Assert.Equal(1, result.AcceptedRows);
        Assert.Equal(3, result.Readings.Count);
        Assert.Contains(result.Readings, x => x.MetricKey == "pneumatic_panel_pressure" && x.Unit == "bar" && x.Value == 9.358);
        Assert.Contains(result.Readings, x => x.MetricKey == "oil_temperature" && x.Unit == "°C" && x.Value == 53.6);
        Assert.Contains(result.Readings, x => x.MetricKey == "motor_current" && x.Unit == "A" && x.Value == 0.04);
        Assert.All(result.Readings, x => { Assert.Equal(DateTimeKind.Unspecified, x.RecordedAt.Kind);
            Assert.Equal(new DateTime(2020, 2, 1), x.RecordedAt); });
    }

    [Theory]
    [InlineData("")]
    [InlineData("not-a-date")]
    [InlineData("2020-02-01T00:00:00Z")]
    public void InvalidTimestampRejectsRow(string time)
    {
        var result = Parse(Header + Row(time: time));
        Assert.Equal(1, result.RejectedRows);
        Assert.Empty(result.Readings);
        Assert.Equal(3, result.RejectedMeasurements);
    }

    [Theory]
    [InlineData("NaN")]
    [InlineData("Infinity")]
    [InlineData("bad")]
    public void InvalidNumericReadingRejectsWholeRow(string value)
    {
        var result = Parse(Header + Row(oil: value));
        Assert.Equal(1, result.RejectedRows);
        Assert.Empty(result.Readings);
    }

    [Fact]
    public void PartialRowKeepsValidReadings()
    {
        var result = Parse(Header + Row(oil: ""));
        Assert.Equal(1, result.AcceptedRows);
        Assert.Equal(1, result.WarningRows);
        Assert.Equal(1, result.MissingMeasurements);
        Assert.Equal(2, result.Readings.Count);
    }

    [Fact]
    public void AllMissingReadingsRejectRow() => Assert.Equal(1,
        Parse(Header + Row(pressure: "", oil: "", current: "")).RejectedRows);

    [Fact]
    public void ValidUnusualValueIsPreserved() => Assert.Contains(Parse(Header + Row(oil: "200")).Readings,
        x => x.MetricKey == "oil_temperature" && x.Value == 200);

    [Fact]
    public void UnknownHeaderIsRejected() => Assert.Throws<CsvImportException>(() => Parse("time,value\n2020,10\n"));

    [Fact]
    public void IncorrectColumnCountRejectsRow() => Assert.Equal(1, Parse(Header + "0,2020-02-01 00:00:00,3\n").RejectedRows);

    [Fact]
    public void EmptyDataIsRejected() => Assert.Throws<CsvImportException>(() => Parse(Header));

    [Fact]
    public void RowLimitRejectsEntireFile() => Assert.Throws<CsvImportException>(() =>
        Parse(Header + string.Concat(Enumerable.Repeat(Row(), MetroPtCsvParser.MaxRows + 1))));

    [Fact]
    public void QuotedFieldsAreSupported() => Assert.Equal(3, Parse(Header + Row(oil: "\"53.6\"")).Readings.Count);
}
