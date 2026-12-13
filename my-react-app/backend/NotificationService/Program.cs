using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi.Models;
using System.Text;
using NotificationService.Data;
using NotificationService.Hubs;
using NotificationService.Services;
using Prometheus;

var builder = WebApplication.CreateBuilder(args);
var migrationJob = string.Equals(Environment.GetEnvironmentVariable("MIGRATION_JOB"), "true", StringComparison.OrdinalIgnoreCase);
if (migrationJob && string.IsNullOrWhiteSpace(builder.Configuration.GetConnectionString("DefaultConnection")))
    throw new InvalidOperationException("ConnectionStrings:DefaultConnection must be configured for a migration job.");
NotificationProductionConfiguration.Validate(
    builder.Configuration,
    builder.Environment.IsProduction() && !migrationJob);

if (builder.Environment.IsProduction() && !migrationJob &&
    string.IsNullOrWhiteSpace(builder.Configuration["InternalAuth:ApiKey"]))
{
    throw new InvalidOperationException("InternalAuth:ApiKey must be configured in Production.");
}

builder.Services.AddControllers();
NotificationRateLimitingConfiguration.AddRateLimiting(
    builder.Services,
    builder.Configuration,
    builder.Environment.IsProduction());
builder.Services.AddHostedService<RuntimeMetricsService>();
var notificationRedisConfiguration = NotificationSignalRConfiguration.GetRedisBackplaneConfiguration(
    builder.Configuration,
    builder.Environment.IsProduction() && !migrationJob);
if (builder.Environment.IsProduction() ||
    builder.Configuration.GetValue("Retention:NotificationCleanupEnabled", false))
{
    builder.Services.AddHostedService<NotificationService.Services.NotificationCleanupService>();
}
builder.Services
    .AddHealthChecks()
    .AddDbContextCheck<NotificationDbContext>("database", tags: ["ready"]);
if (!string.IsNullOrWhiteSpace(notificationRedisConfiguration) && !migrationJob)
{
    builder.Services.AddSingleton<StackExchange.Redis.IConnectionMultiplexer>(
        _ => StackExchange.Redis.ConnectionMultiplexer.Connect(notificationRedisConfiguration));
    builder.Services.AddHealthChecks().AddCheck<RedisConnectivityHealthCheck>("redis", tags: ["ready"]);
}

// База данных для уведомлений.
builder.Services.AddDbContext<NotificationDbContext>(options =>
{
    options.UseNpgsql(builder.Configuration.GetConnectionString("DefaultConnection"))
           .AddInterceptors(new DbMetricsInterceptor(), new DbConnectionMetricsInterceptor())
           .ConfigureWarnings(warnings => warnings.Ignore(Microsoft.EntityFrameworkCore.Diagnostics.RelationalEventId.PendingModelChangesWarning));
});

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

var jwtKey = builder.Configuration["Jwt:Key"];
if (string.IsNullOrWhiteSpace(jwtKey))
{
    throw new InvalidOperationException("Jwt:Key must be configured.");
}

// JWT-аутентификация для API и SignalR.
builder.Services.AddAuthentication(options =>
{
    options.DefaultAuthenticateScheme = JwtBearerDefaults.AuthenticationScheme;
    options.DefaultChallengeScheme = JwtBearerDefaults.AuthenticationScheme;
})
.AddJwtBearer(options =>
{
    options.TokenValidationParameters = new TokenValidationParameters
    {
        ValidateIssuer = true,
        ValidateAudience = true,
        ValidateLifetime = true,
        ValidateIssuerSigningKey = true,
        ValidIssuer = builder.Configuration["Jwt:Issuer"] ?? "TInterestAPI",
        ValidAudience = builder.Configuration["Jwt:Audience"] ?? "TInterestUsers",
        IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtKey))
    };

    options.Events = new JwtBearerEvents
    {
        OnMessageReceived = context =>
        {
            var accessToken = context.Request.Query["access_token"];
            var path = context.HttpContext.Request.Path;
            // SignalR передает токен через query string во время WebSocket рукопожатия.
            if (!string.IsNullOrEmpty(accessToken) && path.StartsWithSegments("/hubs/notifications"))
            {
                context.Token = accessToken;
            }

            return Task.CompletedTask;
        }
    };
});

builder.Services.AddAuthorization();

// SignalR-хаб для доставки уведомлений в реальном времени.
var notificationSignalR = builder.Services.AddSignalR();
if (!string.IsNullOrWhiteSpace(notificationRedisConfiguration))
{
    notificationSignalR.AddStackExchangeRedis(notificationRedisConfiguration, options =>
        options.Configuration.ChannelPrefix = StackExchange.Redis.RedisChannel.Literal("tinterest:notifications"));
}

// Swagger для документации и проверки API.
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(c =>
{
    c.SwaggerDoc("v1", new OpenApiInfo
    {
        Title = "Notification Service",
        Version = "v1"
    });

    c.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
    {
        Name = "Authorization",
        Type = SecuritySchemeType.Http,
        Scheme = "bearer",
        BearerFormat = "JWT",
        In = ParameterLocation.Header,
        Description = "JWT Authorization header using the Bearer scheme."
    });

    c.AddSecurityRequirement(new OpenApiSecurityRequirement
    {
        {
            new OpenApiSecurityScheme
            {
                Reference = new OpenApiReference
                {
                    Type = ReferenceType.SecurityScheme,
                    Id = "Bearer"
                }
            },
            Array.Empty<string>()
        }
    });
});

var app = builder.Build();
app.UseHttpMetrics();
app.Use(async (context, next) =>
{
    var correlationId = context.Request.Headers["X-Correlation-ID"].ToString();
    if (correlationId.Length is > 0 and <= 64 &&
        correlationId.All(character => char.IsAsciiLetterOrDigit(character) || character == '-'))
        context.TraceIdentifier = correlationId;

    context.Response.Headers["X-Correlation-ID"] = context.TraceIdentifier;
    await next();
});

app.UseCors("AllowFrontend");

app.UseSwagger();
app.UseSwaggerUI(c =>
{
    c.SwaggerEndpoint("/swagger/v1/swagger.json", "Notification Service v1");
    c.RoutePrefix = "swagger";
});

if (!app.Environment.IsDevelopment())
{
    app.UseHttpsRedirection();
}

app.UseAuthentication();
app.UseRateLimiter();
app.UseAuthorization();

app.MapControllers();
app.MapHealthChecks("/health/live", new Microsoft.AspNetCore.Diagnostics.HealthChecks.HealthCheckOptions
{
    Predicate = _ => false
});
app.MapHealthChecks("/health/ready", new Microsoft.AspNetCore.Diagnostics.HealthChecks.HealthCheckOptions
{
    Predicate = check => check.Tags.Contains("ready")
});
app.MapMetrics();
// Хаб реального времени для уведомлений.
app.MapHub<NotificationHub>("/hubs/notifications");

// Применение миграций при старте (dev или APPLY_MIGRATIONS=true).
using var scope = app.Services.CreateScope();
var services = scope.ServiceProvider;
var logger = services.GetRequiredService<ILogger<Program>>();
var context = services.GetRequiredService<NotificationDbContext>();

var shouldApplyMigrations = migrationJob || app.Environment.IsDevelopment() ||
    string.Equals(Environment.GetEnvironmentVariable("APPLY_MIGRATIONS"), "true", StringComparison.OrdinalIgnoreCase);

if (shouldApplyMigrations)
{
    const int maxDbAttempts = 10;
    for (var attempt = 1; attempt <= maxDbAttempts; attempt++)
    {
        try
        {
            var pendingMigrations = context.Database.GetPendingMigrations();
            if (pendingMigrations.Any())
            {
                Console.WriteLine($"Applying migrations: {string.Join(", ", pendingMigrations)}");
                await context.Database.MigrateAsync();
                Console.WriteLine("Migrations applied");
            }
            else
            {
                Console.WriteLine("Database is up to date, no migrations needed");
            }

            break;
        }
        catch (Exception ex) when (attempt < maxDbAttempts)
        {
            logger.LogWarning(ex, "Database not ready, retrying {Attempt}/{MaxAttempts}", attempt, maxDbAttempts);
            await Task.Delay(TimeSpan.FromSeconds(3));
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Error while configuring database");
            if (!app.Environment.IsDevelopment())
                throw;

            break;
        }
    }
}
else
{
    logger.LogInformation("Skipping migrations because APPLY_MIGRATIONS is not enabled.");
}

if (migrationJob)
{
    Console.WriteLine("Migration job completed; exiting without starting the web host.");
    return;
}

app.Run();
