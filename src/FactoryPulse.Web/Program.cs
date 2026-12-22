using FactoryPulse.Web.Components;
using FactoryPulse.Web.Services;

var builder = WebApplication.CreateBuilder(args);
var configuredUrl = builder.Configuration["Api:BaseUrl"]
    ?? throw new InvalidOperationException("Configure Api:BaseUrl.");
if (!Uri.TryCreate(configuredUrl, UriKind.Absolute, out var baseUrl) ||
    (baseUrl.Scheme != "http" && baseUrl.Scheme != "https") ||
    !string.IsNullOrEmpty(baseUrl.UserInfo) || !string.IsNullOrEmpty(baseUrl.Query) ||
    !string.IsNullOrEmpty(baseUrl.Fragment))
    throw new InvalidOperationException("Api:BaseUrl must be an absolute HTTP(S) API base URL.");

builder.Services.AddRazorComponents().AddInteractiveServerComponents();
builder.Services.AddHttpClient<FactoryPulseClient>(client =>
{
    client.BaseAddress = new Uri(baseUrl.AbsoluteUri.TrimEnd('/') + "/");
    client.Timeout = TimeSpan.FromMinutes(2);
});

var app = builder.Build();
app.UseAntiforgery();
app.MapStaticAssets();
app.MapRazorComponents<App>().AddInteractiveServerRenderMode();
app.Run();
