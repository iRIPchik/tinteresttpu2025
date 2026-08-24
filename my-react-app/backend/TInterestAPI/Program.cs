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

var builder = WebApplication.CreateBuilder(args);

builder.Configuration.AddJsonFile("auto-login-links.json", optional: true, reloadOnChange: true);

builder.Services.AddDistributedMemoryCache(); // хранилище в памяти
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
});

// HTTP-клиент для вызовов сервиса сообщений.
builder.Services.AddHttpClient("MessengerService", client =>
{
    var baseUrl = builder.Configuration["MessengerService:BaseUrl"] ?? "http://localhost:7032";
    client.BaseAddress = new Uri(baseUrl);
});

// HTTP-клиент для вызовов сервиса хранилища.
builder.Services.AddHttpClient("StorageService", client =>
{
    var baseUrl = builder.Configuration["StorageService:BaseUrl"] ?? "http://localhost:7034";
    client.BaseAddress = new Uri(baseUrl);
});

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

// ──────────────────────────────────────────────────────────────
// MIDDLEWARE — ПРАВИЛЬНЫЙ ПОРЯДОК
// ──────────────────────────────────────────────────────────────
app.UseCors("AllowFrontend");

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
app.UseAuthorization();

app.UseUserActivity();

app.MapControllers();

// ──────────────────────────────────────────────────────────────
// МИГРАЦИИ БАЗЫ ДАННЫХ
// ──────────────────────────────────────────────────────────────
using var scope = app.Services.CreateScope();
var services = scope.ServiceProvider;

var logger = services.GetRequiredService<ILogger<Program>>();
var context = services.GetRequiredService<AppDbContext>();

var shouldApplyMigrations = app.Environment.IsDevelopment() ||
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

            // Гарантированное заполнение справочника Clusters при старте
            var existingClusters = await context.Clusters.Select(c => c.Id).ToListAsync();
            foreach (var cl in TInterestAPI.Services.OnboardingData.Clusters)
            {
                if (!existingClusters.Contains(cl.Id))
                {
                    context.Clusters.Add(new TInterestAPI.Data.Cluster
                    {
                        Id = cl.Id,
                        Code = cl.Code,
                        Name = cl.Name,
                        Family = cl.Family.ToString()
                    });
                }
            }
            await context.SaveChangesAsync();
            Console.WriteLine("Clusters seeded successfully");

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
            break;
        }
    }
}
else
{
    logger.LogInformation("Skipping migrations because APPLY_MIGRATIONS is not enabled.");
}

// ──────────────────────────────────────────────────────────────
Console.WriteLine("TInterest API ЗАПУЩЕН УСПЕШНО!");
Console.WriteLine($"Swagger UI(Нужно перейти по этой ссылке): http://localhost:7031/swagger");

app.Run();
