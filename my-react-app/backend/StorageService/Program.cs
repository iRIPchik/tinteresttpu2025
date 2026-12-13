using Microsoft.Extensions.FileProviders;
using Microsoft.OpenApi.Models;
using Prometheus;
using StorageService;

var builder = WebApplication.CreateBuilder(args);

StorageProductionConfiguration.Validate(
    builder.Configuration,
    builder.Environment.IsProduction());
StorageRateLimitingConfiguration.AddRateLimiting(
    builder.Services,
    builder.Configuration,
    builder.Environment.IsProduction());

builder.Services.AddControllers();
builder.Services.AddHostedService<RuntimeMetricsService>();
builder.Services.AddHealthChecks();

// CORS для React-фронтенда.
builder.Services.AddCors(options =>
{
    options.AddPolicy("AllowFrontend", policy =>
    {
        var originsRaw = builder.Configuration["CORS_ORIGINS"];
        var origins = string.IsNullOrWhiteSpace(originsRaw)
            ? Array.Empty<string>()
            : originsRaw.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

        if (origins.Length == 0)
        {
            policy.WithOrigins(
                "http://localhost:3000",
                "http://127.0.0.1:3000",
                "http://localhost:3001",
                "http://127.0.0.1:3001",
                "http://localhost:8080",
                "http://127.0.0.1:8080"
            );
        }
        else
        {
            policy.WithOrigins(origins);
        }

        policy
            .AllowAnyHeader()
            .AllowAnyMethod()
            .AllowCredentials();
    });
});

builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(c =>
{
    c.SwaggerDoc("v1", new OpenApiInfo
    {
        Title = "Storage Service",
        Version = "v1"
    });
});

var app = builder.Build();
app.UseHttpMetrics();
app.UseRateLimiter();
app.Use(async (context, next) =>
{
    var correlationId = context.Request.Headers["X-Correlation-ID"].ToString();
    if (correlationId.Length is > 0 and <= 64 &&
        correlationId.All(character => char.IsAsciiLetterOrDigit(character) || character == '-'))
        context.TraceIdentifier = correlationId;

    context.Response.Headers["X-Correlation-ID"] = context.TraceIdentifier;
    await next();
});

var storageRoot = Path.Combine(app.Environment.ContentRootPath, "storage");
Directory.CreateDirectory(storageRoot);

var avatarsDir = Path.Combine(storageRoot, "avatars");
Directory.CreateDirectory(avatarsDir);

var uploadsDir = Path.Combine(storageRoot, "uploads");
Directory.CreateDirectory(uploadsDir);

app.UseStaticFiles(new StaticFileOptions
{
    FileProvider = new PhysicalFileProvider(storageRoot),
    RequestPath = "/storage"
});

app.UseStaticFiles(new StaticFileOptions
{
    FileProvider = new PhysicalFileProvider(avatarsDir),
    RequestPath = "/avatars"
});

app.UseStaticFiles(new StaticFileOptions
{
    FileProvider = new PhysicalFileProvider(uploadsDir),
    RequestPath = "/uploads"
});

app.UseCors("AllowFrontend");

app.UseSwagger();
app.UseSwaggerUI(c =>
{
    c.SwaggerEndpoint("/swagger/v1/swagger.json", "Storage Service v1");
    c.RoutePrefix = "swagger";
});

app.UseAuthorization();

app.MapControllers();
app.MapHealthChecks("/health/live", new Microsoft.AspNetCore.Diagnostics.HealthChecks.HealthCheckOptions
{
    Predicate = _ => false
});
app.MapHealthChecks("/health/ready");
app.MapMetrics();

app.Run();
