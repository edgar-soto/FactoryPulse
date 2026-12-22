using System.Globalization;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Components.Forms;

namespace FactoryPulse.Web.Services;

public sealed class FactoryPulseClient(HttpClient http)
{
    public const long MaxFileBytes = 20_000_000;

    public Task<MeasurementPage> GetMeasurementsAsync(string metric, string? from, string? to,
        int limit = 1000, int offset = 0, CancellationToken cancellationToken = default)
    {
        // Preserve the historical source clock: no timezone conversion or fabricated offset.
        var parameters = new Dictionary<string, string>
        {
            ["equipmentId"] = "COMPRESSOR-001", ["metric"] = metric,
            ["limit"] = limit.ToString(CultureInfo.InvariantCulture),
            ["offset"] = offset.ToString(CultureInfo.InvariantCulture)
        };
        if (!string.IsNullOrWhiteSpace(from)) parameters["from"] = from;
        if (!string.IsNullOrWhiteSpace(to)) parameters["to"] = to;
        var query = string.Join("&", parameters.Select(p =>
            Uri.EscapeDataString(p.Key) + "=" + Uri.EscapeDataString(p.Value)));
        return SendAsync<MeasurementPage>(
            new HttpRequestMessage(HttpMethod.Get, "api/measurements?" + query), cancellationToken);
    }

    public async Task<ImportSummary> ImportAsync(IBrowserFile file, CancellationToken cancellationToken = default)
    {
        if (file.Size is <= 0 or > MaxFileBytes)
            throw new InvalidOperationException("Choose a nonempty CSV of at most 20 MB.");
        if (!string.Equals(Path.GetExtension(file.Name), ".csv", StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Choose a .csv file.");

        // Stream to the API instead of storing the upload in the web project.
        // The API independently validates file size, format and contents.
        await using var stream = file.OpenReadStream(MaxFileBytes, cancellationToken);
        using var form = new MultipartFormDataContent();
        var part = new StreamContent(stream);
        part.Headers.ContentType = new MediaTypeHeaderValue("text/csv");
        form.Add(part, "file", Path.GetFileName(file.Name));
        return await SendAsync<ImportSummary>(new HttpRequestMessage(HttpMethod.Post, "api/imports")
        {
            Content = form
        }, cancellationToken);
    }

    private async Task<T> SendAsync<T>(HttpRequestMessage request, CancellationToken cancellationToken) where T : class
    {
        using (request)
        using (var response = await http.SendAsync(request, cancellationToken))
        {
            if (!response.IsSuccessStatusCode)
            {
                string? message = null;
                try
                {
                    using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync(cancellationToken));
                    if (body.RootElement.TryGetProperty("error", out var error) &&
                        error.ValueKind == JsonValueKind.String)
                        message = error.GetString();
                    else if (body.RootElement.TryGetProperty("title", out var title) &&
                        title.ValueKind == JsonValueKind.String)
                        message = title.GetString();
                }
                catch (JsonException) { }
                // Never display raw server exceptions or response HTML.
                throw new InvalidOperationException($"API returned HTTP {(int)response.StatusCode}: {message ?? "Request failed."}");
            }
            return await response.Content.ReadFromJsonAsync<T>(cancellationToken: cancellationToken)
                ?? throw new InvalidOperationException("The API returned an empty response.");
        }
    }
}
