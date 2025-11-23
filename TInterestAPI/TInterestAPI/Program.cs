using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using System.Text;
using TInterestAPI.Data;
using TInterestAPI.Models;
using NSwag.Generation.Processors.Security;

var builder = WebApplication.CreateBuilder(args);

// База данных
builder.Services.AddDbContext<AppDbContext>(options =>
    options.UseSqlServer(builder.Configuration.GetConnectionString("DefaultConnection")));

// Identity
builder.Services.AddIdentity<ApplicationUser, IdentityRole>(options =>
{
    options.Password.RequireDigit = false;
    options.Password.RequireNonAlphanumeric = false;
    options.Password.RequireUppercase = false;
    options.Password.RequiredLength = 6;
})
    .AddEntityFrameworkStores<AppDbContext>()
    .AddDefaultTokenProviders();

// JWT
var key = Encoding.UTF8.GetBytes(builder.Configuration["Jwt:Key"]!);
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
        ValidIssuer = builder.Configuration["Jwt:Issuer"],
        ValidAudience = builder.Configuration["Jwt:Audience"],
        IssuerSigningKey = new SymmetricSecurityKey(key)
    };
});

builder.Services.AddControllers();


builder.Services.AddCors(options =>
    options.AddPolicy("AllowAll", p => p.AllowAnyOrigin().AllowAnyMethod().AllowAnyHeader()));


builder.Services.AddOpenApiDocument(document =>
{
    document.Title = "TInterestAPI";
    document.Version = "v1";

    document.AddSecurity("Bearer", new NSwag.OpenApiSecurityScheme
    {
        Type = NSwag.OpenApiSecuritySchemeType.Http,
        Scheme = "bearer",
        Name = "Authorization",
        In = NSwag.OpenApiSecurityApiKeyLocation.Header,
        BearerFormat = "JWT",
        Description = "JWT Authorization. Вставь: Bearer {токен}"
    });

    document.DocumentProcessors.Add(new SecurityDefinitionAppender(
        "Bearer",
        Enumerable.Empty<string>(),
        new NSwag.OpenApiSecurityScheme
        {
            Type = NSwag.OpenApiSecuritySchemeType.Http,
            Scheme = "bearer",
            Name = "Authorization",
            In = NSwag.OpenApiSecurityApiKeyLocation.Header
        }));
});

var app = builder.Build();

if (app.Environment.IsDevelopment())
{
    app.UseOpenApi();
    app.UseSwaggerUi();  
}

using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

    if (!db.Questions.Any())
    {
        var questions = new List<Question>
        {
            new Question
            {
                Text = "Ваш пол?",
                Type = "radio",
                Options = new List<QuestionOption>
                {
                    new() { Text = "Мужской" },
                    new() { Text = "Женский" }
                }
            },
            new Question
            {
                Text = "Сколько вам лет?",
                Type = "radio",
                Options = new List<QuestionOption>
                {
                    new() { Text = "18–24" },
                    new() { Text = "25–34" },
                    new() { Text = "35–44" },
                    new() { Text = "45+" }
                }
            },
            new Question
            {
                Text = "Ваш город?",
                Type = "radio",
                Options = new List<QuestionOption>
                {
                    new() { Text = "Москва" },
                    new() { Text = "Санкт-Петербург" },
                    new() { Text = "Другой город в России" },
                    new() { Text = "За границей" },
                    new() { Text = "Удалённо (любой город)" }
                }
            },
            new Question
            {
                Text = "Какой у вас опыт работы?",
                Type = "radio",
                Options = new List<QuestionOption>
                {
                    new() { Text = "Нет опыта" },
                    new() { Text = "Менее 1 года" },
                    new() { Text = "1–3 года" },
                    new() { Text = "3–5 лет" },
                    new() { Text = "Более 5 лет" }
                }
            },
            new Question
            {
                Text = "Чем вы увлекаетесь? (можно несколько)",
                Type = "checkbox",
                Options = new List<QuestionOption>
                {
                    new() { Text = "Спорт и фитнес" },
                    new() { Text = "Путешествия" },
                    new() { Text = "Музыка" },
                    new() { Text = "Кино и сериалы" },
                    new() { Text = "Книги" },
                    new() { Text = "Игры" },
                    new() { Text = "Готовка" },
                    new() { Text = "Фотография" }
                }
            },
            new Question
            {
                Text = "Какую зарплату вы хотите (в месяц)?",
                Type = "radio",
                Options = new List<QuestionOption>
                {
                    new() { Text = "До 100 000 ₽" },
                    new() { Text = "100 000 – 200 000 ₽" },
                    new() { Text = "200 000 – 350 000 ₽" },
                    new() { Text = "350 000 – 500 000 ₽" },
                    new() { Text = "Более 500 000 ₽" }
                }
            }
        };

        db.Questions.AddRange(questions);
        await db.SaveChangesAsync();
    }
}

app.UseHttpsRedirection();
app.UseStaticFiles(); 

app.UseCors("AllowAll");
app.UseAuthentication();
app.UseAuthorization();

app.MapControllers();

app.Run();