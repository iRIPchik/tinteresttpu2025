using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json.Nodes;
using MessengerService.Data;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.IdentityModel.Tokens;
using NotificationService.Data;
using Npgsql;
using SimulationService.Application;
using SimulationService.Contracts;
using SimulationService.Domain;
using SimulationService.Infrastructure;
using SimulationService.Infrastructure.Bridge;
using TInterestAPI.Controllers;
using TInterestAPI.Data;
using TInterestAPI.Services;
using Xunit;

namespace TInterestAPI.Tests.SimulationService;

public sealed partial class SimulationSliceTests
{
    // Real MVC binding, login, PostgreSQL, internal notifications and messenger. Only the LLM is scripted.
    [Fact]
    public async Task Isolated_site_match_chat_and_notification_roundtrip()
    {
        await using var simulation = store.Open();
        var cs = new NpgsqlConnectionStringBuilder(simulation.Database.GetConnectionString());
        await using var root = new NpgsqlConnection(cs.ConnectionString);
        await root.OpenAsync();
        async Task<string> Database(string name)
        {
            await using var cmd = new NpgsqlCommand("CREATE DATABASE " + name, root);
            await cmd.ExecuteNonQueryAsync();
            cs.Database = name;
            return cs.ConnectionString;
        }
        var main = await Database("site");
        var chats = await Database("chats");
        var notices = await Database("notices");
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions { EnvironmentName = "Testing", Args = [] });
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        builder.Logging.ClearProviders();
        var jwt = Guid.NewGuid().ToString("N") + Guid.NewGuid().ToString("N");
        builder.Configuration["Jwt:Key"] = jwt;
        builder.Configuration["Jwt:Issuer"] = "local-test";
        builder.Configuration["Jwt:Audience"] = "local-test";
        foreach (var key in new[] { "InternalAuth:ApiKey", "MessengerService:InternalApiKey", "NotificationService:InternalApiKey", "TInterestApi:InternalApiKey" })
            builder.Configuration[key] = "local-internal-test";
        builder.Configuration["NotificationOutbox:Enabled"] = "true";
        var services = builder.Services;
        services.AddDbContext<AppDbContext>(o => o.UseNpgsql(main));
        services.AddDbContext<MessengerDbContext>(o => o.UseNpgsql(chats));
        services.AddDbContext<NotificationDbContext>(o => o.UseNpgsql(notices));
        services.AddIdentityCore<ApplicationUser>().AddEntityFrameworkStores<AppDbContext>();
        services.AddDistributedMemoryCache();
        services.AddSignalR();
        services.AddScoped<ICustomEmailSender, EmailSender>();
        services.AddSingleton<IAvatarImageProcessingQueue, AvatarImageProcessingQueue>();
        services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer(o => o.TokenValidationParameters = new()
        {
            ValidIssuer = "local-test", ValidAudience = "local-test", IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwt))
        });
        string address = "";
        foreach (var name in new[] { "TInterestApi", "NotificationService", "MessengerService" })
            services.AddHttpClient(name, c => c.BaseAddress = new Uri(address));
        var mvc = services.AddControllers();
        mvc.PartManager.ApplicationParts.Clear();
        mvc.AddApplicationPart(typeof(AccountController).Assembly)
            .AddApplicationPart(typeof(MessengerService.Controllers.MessagesController).Assembly)
            .AddApplicationPart(typeof(NotificationService.Controllers.NotificationsController).Assembly);
        await using var app = builder.Build();
        app.UseAuthentication();
        app.UseAuthorization();
        app.MapControllers();
        app.MapPost("/completions", async (HttpContext context) =>
        {
            using var response = await http.PostAsync("https://llm.invalid/completions", new StreamContent(context.Request.Body));
            context.Response.StatusCode = (int)response.StatusCode;
            await response.Content.CopyToAsync(context.Response.Body);
        });
        await app.StartAsync();
        address = app.Urls.Single();
        await using var scope = app.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var messenger = scope.ServiceProvider.GetRequiredService<MessengerDbContext>();
        var notifications = scope.ServiceProvider.GetRequiredService<NotificationDbContext>();
        await db.Database.MigrateAsync();
        Assert.Contains("20261214090000_RemoveLegacySimulationEvents", await db.Database.GetAppliedMigrationsAsync());
        await messenger.Database.MigrateAsync();
        await notifications.Database.MigrateAsync();
        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var users = Enumerable.Range(0, 5).Select(i => new ApplicationUser
        {
            Id = Guid.NewGuid().ToString(), Email = $"agent{i}@example.test", UserName = $"agent{i}@example.test", EmailConfirmed = true,
            FirstName = $"Name{i}", LastName = "Test", Nickname = $"@agent{i}", IsOnboardingCompleted = true
        }).ToArray();
        foreach (var user in users)
        {
            Assert.True((await userManager.CreateAsync(user, "Local_Test_2026!")).Succeeded);
            db.OnboardingAnswers.AddRange(OnboardingData.Questions.Select(question => new OnboardingAnswer
            {
                UserId = user.Id, QuestionId = question.Id, SelectedOptionIds = [question.Options[0].Id], AnsweredAt = DateTime.UtcNow
            }));
            db.UserClusters.Add(new UserCluster { UserId = user.Id, ClusterId = 1, IsPrimary = true, Score = 0.9f, UpdatedAt = DateTime.UtcNow });
            if (user != users[0]) db.Likes.Add(new Like { FromUserId = user.Id, ToUserId = users[0].Id });
        }
        await db.SaveChangesAsync();
        var persona = config.Agents[0] with { SiteUserId = users[0].Id };
        Environment.SetEnvironmentVariable(persona.SecretRef, Wire.Json(new Login(users[0].Email!, "Local_Test_2026!")));
        var experiment = config with { Agents = [persona], Settings = config.Settings with { SiteUrl = address,
            MessengerUrl = address, NotificationUrl = address, ModelUrl = address + "/completions" } };
        using var client = new HttpClient();
        var cache = new TokenCache();
        var runner = new SimulationController(store, cache, client);
        var run = await store.Create(experiment);
        var lease = await Claim(run);
        await runner.Handle(lease);
        Assert.Equal(4, await db.ProfileViews.CountAsync());
        Assert.True(await db.Likes.AnyAsync(l => l.FromUserId == users[0].Id));
        var conversation = await messenger.Conversations.SingleAsync();
        Assert.True(await notifications.Notifications.AnyAsync(n => n.Type == "mutual_like" && n.UserId == users[0].Id));
        clock.Time = clock.Time.AddMinutes(1);
        await runner.Handle(await Claim(run));
        site.Mode = "send";
        site.Choices = 0;
        await runner.Handle(await Claim(run));
        var message = await messenger.Messages.SingleAsync();
        Assert.Equal("reply", message.Text);
        Assert.NotNull(message.ClientOperationId);
        client.DefaultRequestHeaders.Authorization = new("Bearer", cache.Tokens[lease.AgentId]);
        var path = address + "/api/conversations/" + conversation.Id + "/messages";
        using var replay = await client.PostAsJsonAsync(path, new { message.Text, message.ClientOperationId });
        Assert.Equal(HttpStatusCode.OK, replay.StatusCode);
        using var conflict = await client.PostAsJsonAsync(path, new { text = "different", message.ClientOperationId });
        Assert.Equal(HttpStatusCode.Conflict, conflict.StatusCode);
        Assert.Equal(1, await messenger.Messages.CountAsync());
        Assert.Equal(1, await messenger.OutboxMessages.CountAsync());
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync(path + "/operations/" + message.ClientOperationId)).StatusCode);
        Assert.DoesNotContain(users[0].Id, string.Join(" ", site.Requests));
        Assert.Contains("mutual_like", string.Join(" ", site.Requests));
        var logs = await simulation.ApiCallLogs.Where(a => simulation.Events.Any(e => e.RunId == run && e.EventId == a.EventId)).ToListAsync();
        Assert.All(logs, log => Assert.True(log.Status == "succeeded", $"{log.ToolName}: {log.HttpStatus}"));
        foreach (var mode in new[] { "notice", "history", "search", "read" })
        {
            site.Mode = mode;
            site.Choices = 0;
            var additional = await store.Create(experiment);
            await runner.Handle(await Claim(additional));
            var attempts = await simulation.ApiCallLogs.Where(a => simulation.Events.Any(e => e.RunId == additional && e.EventId == a.EventId)).ToListAsync();
            Assert.All(attempts, a => Assert.True(a.Status == "succeeded", $"{mode} {a.ToolName}: {a.HttpStatus}"));
            logs.AddRange(attempts);
        }
        Assert.False(await notifications.Notifications.AnyAsync(n => n.Type == "mutual_like" && n.UserId == users[0].Id));
        Assert.Empty(Catalog.Fields.Keys.Except(logs.Select(l => l.ToolName)));
        await app.StopAsync();
    }
}
