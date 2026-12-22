using System.Net;
using System.Text;
using FactoryPulse.Web.Services;
using Microsoft.AspNetCore.Components.Forms;
using Xunit;

namespace FactoryPulse.Tests;

public sealed class FactoryPulseClientTests
{
    private static FactoryPulseClient Client(Func<HttpRequestMessage, Task<HttpResponseMessage>> respond)
    {
        var client = new HttpClient(new StubHandler(respond)) { BaseAddress = new Uri("http://127.0.0.1:5080/") };
        return new FactoryPulseClient(client);
    }

    private static HttpResponseMessage Json(HttpStatusCode status, string content) =>
        new(status) { Content = new StringContent(content, Encoding.UTF8, "application/json") };

    [Fact]
    public async Task QueryEncodesFiltersAndPreservesFlags()
    {
        var client = Client(request =>
        {
            Assert.Equal(HttpMethod.Get, request.Method);
            Assert.Equal("/api/measurements", request.RequestUri!.AbsolutePath);
            var query = Uri.UnescapeDataString(request.RequestUri.Query);
            Assert.Contains("equipmentId=COMPRESSOR-001", query);
            Assert.Contains("metric=oil_temperature", query);
            Assert.Contains("from=2020-02-01T09:00:00", query);
            Assert.Contains("limit=100", query);
            Assert.Contains("offset=200", query);
            Assert.DoesNotContain("to=", query);
            return Task.FromResult(Json(HttpStatusCode.OK, """
                {"limit":100,"offset":200,"count":1,"hasMore":false,"items":[
                {"id":2,"equipmentId":"COMPRESSOR-001","recordedAt":"2020-02-01T09:13:23",
                "metricKey":"oil_temperature","value":60.275,"unit":"°C",
                "condition":"above_threshold","upperThreshold":60}]}
                """));
        });
        var page = await client.GetMeasurementsAsync("oil_temperature", "2020-02-01T09:00:00", "", 100, 200);
        var item = Assert.Single(page.Items);
        Assert.Equal("above_threshold", item.Condition);
        Assert.Equal<double?>(60, item.UpperThreshold);
        Assert.Equal(DateTimeKind.Unspecified, item.RecordedAt.Kind);
        Assert.Equal(200, page.Offset);
    }

    [Fact]
    public async Task QueryDisplaysStructuredApiError()
    {
        var client = Client(_ => Task.FromResult(Json(HttpStatusCode.BadRequest,
            """{"error":"Invalid from timestamp."}""")));
        var error = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            client.GetMeasurementsAsync("oil_temperature", "incorrect", null));
        Assert.Contains("HTTP 400", error.Message);
        Assert.Contains("Invalid from timestamp", error.Message);
    }

    [Fact]
    public async Task UploadUsesMultipartFileFieldAndReadsSummary()
    {
        var file = new StubFile("sample.csv", 4);
        var client = Client(async request =>
        {
            Assert.Equal(HttpMethod.Post, request.Method);
            Assert.Equal("/api/imports", request.RequestUri!.AbsolutePath);
            var multipart = Assert.IsType<MultipartFormDataContent>(request.Content);
            var part = Assert.Single(multipart);
            Assert.Equal("file", part.Headers.ContentDisposition!.Name!.Trim('"'));
            Assert.Equal("sample.csv", part.Headers.ContentDisposition.FileName!.Trim('"'));
            Assert.Equal("a,b\n", await part.ReadAsStringAsync());
            return Json(HttpStatusCode.OK, """
                {"id":"00000000-0000-0000-0000-000000000001","datasetName":"MetroPT-3",
                "sourceReference":"https://doi.org/10.24432/C5VW3R","license":"CC BY 4.0",
                "mappingVersion":"metropt3-v1","fileName":"sample.csv","sha256":"test",
                "importedAtUtc":"2026-12-21T00:00:00Z","rowsProcessed":1,"acceptedRows":1,
                "rejectedRows":0,"warningRows":0,"insertedMeasurements":0,"duplicateMeasurements":3,
                "conflictingMeasurements":0,"missingMeasurements":0,"rejectedMeasurements":0,
                "diagnosticCount":0,"diagnostics":[],"diagnosticsTruncated":false,"elapsedMilliseconds":12}
                """);
        });

        var result = await client.ImportAsync(file);
        Assert.Equal(3, result.DuplicateMeasurements);
        Assert.Equal(0, result.InsertedMeasurements);
        Assert.Equal(FactoryPulseClient.MaxFileBytes, file.RequestedLimit);
    }

    [Theory]
    [InlineData("sample.csv", 20_000_001)]
    [InlineData("sample.csv", 0)]
    [InlineData("sample.txt", 4)]
    public async Task UnsupportedFileIsRejectedBeforeMakingRequest(string name, long size)
    {
        var client = Client(_ => throw new InvalidOperationException("Unexpected HTTP call"));
        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => client.ImportAsync(new StubFile(name, size)));
        Assert.NotEqual("Unexpected HTTP call", ex.Message);
    }

    private sealed class StubHandler(Func<HttpRequestMessage, Task<HttpResponseMessage>> respond) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) => respond(request);
    }

    private sealed class StubFile(string name, long size) : IBrowserFile
    {
        public string Name => name;
        public DateTimeOffset LastModified => DateTimeOffset.UnixEpoch;
        public long Size => size;
        public string ContentType => "text/csv";
        public long RequestedLimit { get; private set; }
        public Stream OpenReadStream(long maxAllowedSize = 512_000, CancellationToken cancellationToken = default)
        {
            RequestedLimit = maxAllowedSize;
            return new MemoryStream(Encoding.UTF8.GetBytes("a,b\n"));
        }
    }
}
