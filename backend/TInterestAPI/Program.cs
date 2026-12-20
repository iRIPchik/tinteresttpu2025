using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi.Models;
using System.Text;
using TInterestAPI.Data;
using TInterestAPI.Models;
using TInterestAPI.Services;
using TInterestAPI.Middlewares;
using TInterestAPI.Filters;
using Prometheus;

var builder = WebApplication.CreateBuilder(args);
var migrationJob = string.Equals(Environment.GetEnvironmentVariable("MIGRATION_JOB"), "true", StringComparison.OrdinalIgnoreCase);
if (migrationJob && string.IsNullOrWhiteSpace(builder.Configuration.GetConnectionString("DefaultConnection")))
    throw new InvalidOperationException("ConnectionStrings:DefaultConnection must be configured for a migration job.");
TInterestProductionConfiguration.Validate(
    builder.Configuration,
    builder.Environment.IsProduction() && !migrationJob);
if (builder.Environment.IsProduction() && !migrationJob &&
    string.IsNullOrWhiteSpace(builder.Configuration["InternalAuth:ApiKey"]))
{
    throw new InvalidOperationException("InternalAuth:ApiKey must be configured in Production.");
}
if (builder.Environment.IsProduction() && !migrationJob &&
    string.IsNullOrWhiteSpace(builder.Configuration["NotificationService:InternalApiKey"]))
{
    throw new InvalidOperationException(
        "NotificationService:InternalApiKey must be configured in Production.");
}
if (builder.Environment.IsProduction() && !migrationJob &&
    string.IsNullOrWhiteSpace(builder.Configuration["MessengerService:InternalApiKey"]))
{
    throw new InvalidOperationException(
        "MessengerService:InternalApiKey must be configured in Production.");
}

builder.Services.AddHttpContextAccessor();
builder.Services.AddTransient<CorrelationHeaderHandler>();
builder.Services.AddTransient<ResilientHttpMessageHandler>();
RateLimitingConfiguration.AddApiRateLimiting(
    builder.Services,
    builder.Configuration,
    builder.Environment.IsProduction());

builder.Configuration.AddJsonFile("auto-login-links.json", optional: true, reloadOnChange: true);

var redisConfiguration = builder.Configuration["Redis:Configuration"];
if (builder.Environment.IsProduction() && !migrationJob && string.IsNullOrWhiteSpace(redisConfiguration))
{
    throw new InvalidOperationException(
        "Redis:Configuration must be configured in Production; in-memory distributed cache is demo-only.");
}

if (string.IsNullOrWhiteSpace(redisConfiguration))
{
    // Demo/local default. Production should provide Redis:Configuration.
    builder.Services.AddDistributedMemoryCache();
}
else
{
    builder.Services.AddSingleton<StackExchange.Redis.IConnectionMultiplexer>(
        _ => StackExchange.Redis.ConnectionMultiplexer.Connect(redisConfiguration));
    builder.Services.AddStackExchangeRedisCache(options =>
    {
        options.Configuration = redisConfiguration;
        options.InstanceName = builder.Configuration["Redis:InstanceName"] ?? "tinterest:";
    });
}
builder.Services.AddSession(options =>
{
    options.IdleTimeout = TimeSpan.FromMinutes(30); // время жизни сеанса
    options.Cookie.HttpOnly = true;
    options.Cookie.IsEssential = true;
});

// ──────────────────────────────────────────────────────────────
// БАЗА ДАННЫХ (Supabase)
// ──────────────────────────────────────────────────────────────
builder.Services.AddDbContext<AppDbContext>(opt =>
{
    opt.UseNpgsql(builder.Configuration.GetConnectionString("DefaultConnection"))
       .AddInterceptors(new DbMetricsInterceptor(), new DbConnectionMetricsInterceptor())
       .EnableDetailedErrors()
       .ConfigureWarnings(warnings => warnings.Ignore(Microsoft.EntityFrameworkCore.Diagnostics.RelationalEventId.PendingModelChangesWarning));

    if (builder.Environment.IsDevelopment())
    {
        opt.EnableSensitiveDataLogging()
           .LogTo(Console.WriteLine, LogLevel.Information);
    }
});

// ──────────────────────────────────────────────────────────────
// IDENTITY
// ──────────────────────────────────────────────────────────────
builder.Services.AddIdentity<ApplicationUser, IdentityRole>(options =>

{
    options.SignIn.RequireConfirmedEmail = true;
    options.Password.RequireDigit = true;
    options.Password.RequiredLength = 6;
    options.User.RequireUniqueEmail = true;
})
.AddEntityFrameworkStores<AppDbContext>()
.AddDefaultTokenProviders();

// ──────────────────────────────────────────────────────────────
// SMTP (Mail.ru - исправленный порт)
// ──────────────────────────────────────────────────────────────
builder.Services.Configure<SmtpSettings>(builder.Configuration.GetSection("SmtpSettings"));
builder.Services.Configure<AutoLoginOptions>(builder.Configuration.GetSection("AutoLogin"));
builder.Services.AddScoped<ICustomEmailSender, EmailSender>();
builder.Services.AddScoped<IUserClusterService, UserClusterService>();
builder.Services.AddScoped<MatchingRankingQueryService>();
builder.Services.AddScoped<AvatarStorageReferenceLookup>();
builder.Services.AddSingleton<AvatarImageProcessingQueue>();
builder.Services.AddSingleton<IAvatarImageProcessingQueue>(sp =>
    sp.GetRequiredService<AvatarImageProcessingQueue>());
builder.Services.AddHostedService(sp => sp.GetRequiredService<AvatarImageProcessingQueue>());
builder.Services.AddHostedService<ProfileViewCleanupService>();
builder.Services.AddHostedService<RuntimeMetricsService>();
if (builder.Environment.IsProduction() ||
    builder.Configuration.GetValue("Retention:AvatarTempCleanupEnabled", false))
{
    builder.Services.AddHostedService<TemporaryAvatarUploadCleanupService>();
}
if (builder.Environment.IsProduction() ||
    builder.Configuration.GetValue("Retention:PersistentStorageCleanupEnabled", false))
{
    builder.Services.AddHostedService<AvatarStorageReconciliationService>();
}

// ⭐ 4. КОРРЕКТНЫЕ НАСТРОЙКИ ДЛЯ MAIL.RU
// Mail.ru использует порт 465 с SSL или порт 587 с STARTTLS
// В вашем appsettings.json порт 465 - это правильно для SSL

// ──────────────────────────────────────────────────────────────
// JWT
// ──────────────────────────────────────────────────────────────
var jwtKey = builder.Configuration["Jwt:Key"];
if (string.IsNullOrWhiteSpace(jwtKey))
{
    throw new InvalidOperationException("Jwt:Key must be configured.");
}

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
});

builder.Services.AddAuthorization();

// HTTP-клиент для вызовов сервиса уведомлений.
builder.Services.AddHttpClient("NotificationService", client =>
{
    var baseUrl = builder.Configuration["NotificationService:BaseUrl"] ?? "http://localhost:7033";
    client.BaseAddress = new Uri(baseUrl);
    client.Timeout = TimeSpan.FromSeconds(builder.Configuration.GetValue("HttpClients:TimeoutSeconds", 10));
}).AddHttpMessageHandler<CorrelationHeaderHandler>()
  .AddHttpMessageHandler<ResilientHttpMessageHandler>();

// HTTP-клиент для вызовов сервиса сообщений.
builder.Services.AddHttpClient("MessengerService", client =>
{
    var baseUrl = builder.Configuration["MessengerService:BaseUrl"] ?? "http://localhost:7032";
    client.BaseAddress = new Uri(baseUrl);
    client.Timeout = TimeSpan.FromSeconds(builder.Configuration.GetValue("HttpClients:TimeoutSeconds", 10));
}).AddHttpMessageHandler<CorrelationHeaderHandler>()
  .AddHttpMessageHandler<ResilientHttpMessageHandler>();

// HTTP-клиент для вызовов сервиса хранилища.
builder.Services.AddHttpClient("StorageService", client =>
{
    var baseUrl = builder.Configuration["StorageService:BaseUrl"] ?? "http://localhost:7034";
    client.BaseAddress = new Uri(baseUrl);
    client.Timeout = TimeSpan.FromSeconds(builder.Configuration.GetValue("HttpClients:TimeoutSeconds", 30));
    var apiKey = builder.Configuration["InternalAuth:ApiKey"];
    if (!string.IsNullOrWhiteSpace(apiKey))
        client.DefaultRequestHeaders.Add("X-Internal-Api-Key", apiKey);
}).AddHttpMessageHandler<CorrelationHeaderHandler>()
  .AddHttpMessageHandler<ResilientHttpMessageHandler>();

// ──────────────────────────────────────────────────────────────
// SWAGGER (упрощенная конфигурация)
// ──────────────────────────────────────────────────────────────
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(c =>
{
    c.SwaggerDoc("v1", new OpenApiInfo
    {
        Title = "TInterest API",
        Version = "v1",
        Description = "",
        Contact = new OpenApiContact
        {
            Name = "TInterest Team",
            Email = "TinterestOfficial@gmail.com"
        }
    });

    c.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
    {
        Name = "Authorization",
        Type = SecuritySchemeType.Http,
        Scheme = "bearer",
        BearerFormat = "JWT",
        In = ParameterLocation.Header,
        Description = "Введите JWT токен: Bearer {ваш_токен}"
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

builder.Services.AddControllers();
builder.Services.AddScoped<UploadMetricsActionFilter>();
builder.Services.AddScoped<AvatarRequestSizeLimitFilter>();
builder.Services
    .AddHealthChecks()
    .AddDbContextCheck<AppDbContext>("database", tags: ["ready"]);
if (!string.IsNullOrWhiteSpace(redisConfiguration) && !migrationJob)
    builder.Services.AddHealthChecks().AddCheck<RedisConnectivityHealthCheck>("redis", tags: ["ready"]);

// ⭐ 5. CORS ДЛЯ ФРОНТЕНДА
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
                    "http://localhost:3002",
                    "http://127.0.0.1:3002",
                    "http://localhost:3003",
                    "http://127.0.0.1:3003",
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
            .WithExposedHeaders("X-Match-Session")
            .AllowCredentials();

    });
});

var app = builder.Build();
app.Use(async (context, next) =>
{
    var correlationId = context.Request.Headers["X-Correlation-ID"].ToString();
    if (correlationId.Length is > 0 and <= 64 &&
        correlationId.All(character => char.IsAsciiLetterOrDigit(character) || character == '-'))
        context.TraceIdentifier = correlationId;

    context.Response.Headers["X-Correlation-ID"] = context.TraceIdentifier;
    await next();
});

// ──────────────────────────────────────────────────────────────
// MIDDLEWARE — ПРАВИЛЬНЫЙ ПОРЯДОК
// ──────────────────────────────────────────────────────────────
app.UseCors("AllowFrontend");
app.UseHttpMetrics();

app.UseStaticFiles(new StaticFileOptions
{
    OnPrepareResponse = ctx =>
    {
        var path = ctx.Context.Request.Path;
        if (path.StartsWithSegments("/avatars") ||
            path.StartsWithSegments("/uploads"))
        {
            ctx.Context.Response.Headers.CacheControl = "public, max-age=604800, stale-while-revalidate=86400";
        }
    }
});

app.Use((context, next) =>
{
    var path = context.Request.Path.Value;
    if (!string.IsNullOrEmpty(path) && path.Length > 1 && path.EndsWith("/"))
    {
        context.Request.Path = path.TrimEnd('/');
    }

    return next();
});

app.UseSwagger();
app.UseSwaggerUI(c =>
{
    c.SwaggerEndpoint("/swagger/v1/swagger.json", "TInterest API v1");
    c.RoutePrefix = "swagger";
    c.ConfigObject.AdditionalItems["schemes"] = new[] { "http" };
});

if (!app.Environment.IsDevelopment())
{
    app.UseHttpsRedirection();
}

// ←←←←← СЕССИИ ДОЛЖНЫ БЫТЬ ЗДЕСЬ! ДО Authentication/Authorization
app.UseSession();

// Аутентификация и авторизация — ПОСЛЕ сессий
app.UseAuthentication();
app.UseRateLimiter();
app.UseAuthorization();

app.UseUserActivity();

app.MapControllers();
app.MapMetrics();
app.MapHealthChecks("/health/live", new Microsoft.AspNetCore.Diagnostics.HealthChecks.HealthCheckOptions
{
    Predicate = _ => false
});
app.MapHealthChecks("/health/ready", new Microsoft.AspNetCore.Diagnostics.HealthChecks.HealthCheckOptions
{
    Predicate = check => check.Tags.Contains("ready")
});

// ──────────────────────────────────────────────────────────────
// МИГРАЦИИ БАЗЫ ДАННЫХ
// ──────────────────────────────────────────────────────────────
{
    using var scope = app.Services.CreateScope();
    var services = scope.ServiceProvider;

    var logger = services.GetRequiredService<ILogger<Program>>();
    var context = services.GetRequiredService<AppDbContext>();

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
                if (app.Environment.IsProduction() ||
                    app.Configuration.GetValue<bool>("Startup:FailOnMigrationError"))
                    throw;
            }
        }
    }
    else
    {
        logger.LogInformation("Skipping migrations because APPLY_MIGRATIONS is not enabled.");
    }
}

// ──────────────────────────────────────────────────────────────
Console.WriteLine("TInterest API ЗАПУЩЕН УСПЕШНО!");
Console.WriteLine($"Swagger UI(Нужно перейти по этой ссылке): http://localhost:7031/swagger");

if (migrationJob)
{
    Console.WriteLine("Migration job completed; exiting without starting the web host.");
    return;
}

app.Run();
