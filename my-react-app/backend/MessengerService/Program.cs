using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi.Models;
using Microsoft.Extensions.FileProviders;
using System.Text;
using MessengerService.Data;
using MessengerService.Hubs;
using MessengerService.Services;

// Точка входа мессенджера: настройка БД, auth, CORS, SignalR и Swagger.
if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("ASPNETCORE_URLS")))
{
    Environment.SetEnvironmentVariable("ASPNETCORE_URLS", "http://localhost:7032");
}

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllers();

// База данных для диалогов и сообщений.
builder.Services.AddDbContext<MessengerDbContext>(options =>
{
    options.UseNpgsql(builder.Configuration.GetConnectionString("DefaultConnection"));
});

// CORS для React-фронтенда.
builder.Services.AddCors(options =>
{
    options.AddPolicy("AllowFrontend", policy =>
    {
        policy
            .WithOrigins(
                "http://localhost:3000",
                "http://127.0.0.1:3000",
                "http://localhost:3001",
                "http://127.0.0.1:3001"
            )
            .AllowAnyHeader()
            .AllowAnyMethod()
            .AllowCredentials();
    });
});

var jwtKey = builder.Configuration["Jwt:Key"] ?? "MySuperSecretKey1234567890_AtLeast32Characters_abcdef1234567890";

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
            if (!string.IsNullOrEmpty(accessToken) && path.StartsWithSegments("/hubs/chat"))
            {
                context.Token = accessToken;
            }

            return Task.CompletedTask;
        }
    };
});

builder.Services.AddAuthorization();

// SignalR-хаб для доставки сообщений в реальном времени.
builder.Services.AddSignalR();

// HTTP-клиент для вызовов сервиса уведомлений.
builder.Services.AddHttpClient("NotificationService", client =>
{
    var baseUrl = builder.Configuration["NotificationService:BaseUrl"] ?? "http://localhost:7033";
    client.BaseAddress = new Uri(baseUrl);
});

// HTTP-клиент для проверки блокировок в основном API.
builder.Services.AddHttpClient("TInterestApi", client =>
{
    var baseUrl = builder.Configuration["TInterestApi:BaseUrl"] ?? "http://localhost:7031";
    client.BaseAddress = new Uri(baseUrl);
});

builder.Services.AddHostedService<TempUploadsCleanupService>();

// Swagger для документации и проверки API.
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(c =>
{
    c.SwaggerDoc("v1", new OpenApiInfo
    {
        Title = "Messenger Service",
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

// Отключаем HTTPS-редирект (как в основном API для dev).
builder.Services.AddHttpsRedirection(options =>
{
    options.HttpsPort = null;
});

var app = builder.Build();

var uploadsRoot = Path.Combine(app.Environment.ContentRootPath, "uploads");
Directory.CreateDirectory(uploadsRoot);
app.UseStaticFiles(new StaticFileOptions
{
    FileProvider = new PhysicalFileProvider(uploadsRoot),
    RequestPath = "/uploads"
});

app.UseCors("AllowFrontend");

app.UseSwagger();
app.UseSwaggerUI(c =>
{
    c.SwaggerEndpoint("/swagger/v1/swagger.json", "Messenger Service v1");
    c.RoutePrefix = "swagger";
});

app.UseAuthentication();
app.UseAuthorization();

app.MapControllers();
// Хаб реального времени для чата.
app.MapHub<ChatHub>("/hubs/chat");

// Применение миграций при старте (dev или APPLY_MIGRATIONS=true).
using var scope = app.Services.CreateScope();
var services = scope.ServiceProvider;
var logger = services.GetRequiredService<ILogger<Program>>();
var context = services.GetRequiredService<MessengerDbContext>();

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

app.Run();
