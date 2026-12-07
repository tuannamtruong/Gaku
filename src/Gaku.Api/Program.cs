using Gaku.Application.Extensions;
using Gaku.Infrastructure.Extensions;
using Prometheus;
using Gaku.Api.Endpoints;
using Scalar.AspNetCore;

DotNetEnv.Env.TraversePath().Load();

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddApplication();
builder.Services.AddInfrastructure(builder.Configuration);

builder.Services.AddOpenApi();

// Separate port so /metrics stays off the Service port the Ingress routes to. Unset outside Kubernetes.
if (builder.Configuration.GetValue<int?>("METRICS_PORT") is { } metricsPort)
    builder.Services.AddMetricServer(options => options.Port = (ushort)metricsPort);
builder.Services.AddCors(options =>
    options.AddDefaultPolicy(policy =>
        policy.AllowAnyOrigin().AllowAnyMethod().AllowAnyHeader()));

WebApplication app = builder.Build();

using (IServiceScope scope = app.Services.CreateScope())
{
    var seeder = scope.ServiceProvider.GetRequiredService<Gaku.Infrastructure.Data.DataSeeder>();
    try { await seeder.SeedAsync(); }
    catch (Exception ex)
    {
        var logger = scope.ServiceProvider.GetRequiredService<ILogger<Program>>();
        logger.LogError(ex, "Seeding failed — continuing without seed data");
    }
}

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
    app.MapScalarApiReference();
}

app.UseCors();
app.UseHttpsRedirection();

app.MapGet("/api/health", () => Results.Ok());
app.MapGet("/api/echo", (HttpContext ctx) => Results.Ok(new
{
    Pod = Environment.MachineName,
    PodIp = Environment.GetEnvironmentVariable("POD_IP"),
    Node = Environment.GetEnvironmentVariable("NODE_NAME"),
    ClientIp = ctx.Connection.RemoteIpAddress?.ToString(),
    Utc = DateTime.UtcNow
}));

app.MapTrailEndpoints();
app.MapMapEndpoints();

app.Run();

// Expose for integration tests
public partial class Program { }
