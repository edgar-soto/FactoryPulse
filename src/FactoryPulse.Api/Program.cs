using FactoryPulse.Api.Data;
using FactoryPulse.Api.Services;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);
var connectionString = builder.Configuration.GetConnectionString("FactoryPulse")
    ?? throw new InvalidOperationException("Configure ConnectionStrings:FactoryPulse using user secrets or an environment variable.");
builder.Services.AddDbContext<FactoryPulseDbContext>(options => options.UseNpgsql(connectionString));
builder.Services.AddScoped<MetroPtImportService>();
builder.Services.AddScoped<MeasurementQueryService>();
var upperLimit = builder.Configuration.GetValue<double?>("Thresholds:OilTemperatureUpperLimit")
    ?? throw new InvalidOperationException("Configure Thresholds:OilTemperatureUpperLimit.");
builder.Services.AddSingleton(new ThresholdEvaluationService(upperLimit));
builder.Services.AddControllers();
var app = builder.Build();
app.MapControllers();
app.MapGet("/health", () => Results.Ok(new { status = "running" }));
app.Run();

public partial class Program { }
