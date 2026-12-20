using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Npgsql;
using System.Security.Claims;
using Testcontainers.PostgreSql;
using TInterestAPI.Controllers;
using TInterestAPI.Data;
using TInterestAPI.Services;
using Xunit;

namespace TInterestAPI.Tests;

public sealed class UserClusterServiceIntegrationTests : IAsyncLifetime
{
    private readonly PostgreSqlContainer _postgres = new PostgreSqlBuilder()
        .WithImage("postgres:16-alpine")
        .Build();

    public async Task InitializeAsync()
    {
        await _postgres.StartAsync();

        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseNpgsql(_postgres.GetConnectionString())
            .Options;

        await using var context = new AppDbContext(options);
        await context.Database.MigrateAsync();

        var userId = Guid.NewGuid().ToString();
        context.Users.Add(new ApplicationUser
        {
            Id = userId,
            UserName = "cluster-test@example.test",
            NormalizedUserName = "CLUSTER-TEST@EXAMPLE.TEST",
            Email = "cluster-test@example.test",
            NormalizedEmail = "CLUSTER-TEST@EXAMPLE.TEST",
            IsOnboardingCompleted = true,
            FirstName = "Cluster",
            LastName = "Test",
            Nickname = "@cluster-test"
        });

        context.OnboardingAnswers.AddRange(
            OnboardingData.Questions.Select(question => new OnboardingAnswer
            {
                UserId = userId,
                QuestionId = question.Id,
                SelectedOptionIds = [question.Options[0].Id],
                AnsweredAt = DateTime.UtcNow
            }));

        context.UserClusters.Add(new UserCluster
        {
            UserId = userId,
            ClusterId = 1,
            Score = 0.75f,
            IsPrimary = true,
            UpdatedAt = DateTime.UtcNow
        });

        await context.SaveChangesAsync();

    }

    public async Task DisposeAsync()
    {
        await _postgres.DisposeAsync();
    }

    [Fact]
    public async Task RecalculateAsync_RestoresPreviousClustersWhenReplacementFails()
    {
        var userId = await GetUserIdAsync();
        var options = CreateDbOptions();

        await CreateRejectClusterInsertTriggerAsync();
        try
        {
            await using (var context = new AppDbContext(options))
            {
                var service = new UserClusterService(context);
                await Assert.ThrowsAsync<DbUpdateException>(() => service.RecalculateAsync(userId));
            }
        }
        finally
        {
            await DropRejectClusterInsertTriggerAsync();
        }

        await using var verificationContext = new AppDbContext(options);
        var savedClusters = await verificationContext.UserClusters
            .AsNoTracking()
            .Where(cluster => cluster.UserId == userId)
            .ToListAsync();

        var savedCluster = Assert.Single(savedClusters);
        Assert.Equal(1, savedCluster.ClusterId);
        Assert.Equal(0.75f, savedCluster.Score);
        Assert.True(savedCluster.IsPrimary);
    }

    [Fact]
    public async Task RecalculateAsync_RejectsEmptyAnswersBeforeReplacingClusters()
    {
        var userId = await GetUserIdAsync();
        try
        {
            await using (var context = new AppDbContext(CreateDbOptions()))
            {
                var answers = await context.OnboardingAnswers
                    .Where(answer => answer.UserId == userId)
                    .ToListAsync();
                foreach (var answer in answers)
                    answer.SelectedOptionIds = Array.Empty<int>();
                await context.SaveChangesAsync();
            }

            await using (var context = new AppDbContext(CreateDbOptions()))
            {
                await Assert.ThrowsAsync<InvalidOperationException>(
                    () => new UserClusterService(context).RecalculateAsync(userId));
            }

            await using var verificationContext = new AppDbContext(CreateDbOptions());
            var savedClusters = await verificationContext.UserClusters
                .AsNoTracking()
                .Where(cluster => cluster.UserId == userId)
                .ToListAsync();
            var savedCluster = Assert.Single(savedClusters);
            Assert.Equal(1, savedCluster.ClusterId);
            Assert.Equal(0.75f, savedCluster.Score);
        }
        finally
        {
            await using var context = new AppDbContext(CreateDbOptions());
            var answers = await context.OnboardingAnswers
                .Where(answer => answer.UserId == userId)
                .ToListAsync();
            foreach (var answer in answers)
            {
                var question = OnboardingData.Questions.Single(q => q.Id == answer.QuestionId);
                answer.SelectedOptionIds = [question.Options[0].Id];
            }
            await context.SaveChangesAsync();
        }
    }

    [Fact]
    public async Task ClusterReferenceData_IsSeededFromOnboardingDefinitions()
    {
        await using var context = new AppDbContext(CreateDbOptions());
        var clusters = await context.Clusters
            .AsNoTracking()
            .OrderBy(cluster => cluster.Id)
            .ToListAsync();

        Assert.Equal(OnboardingData.Clusters.Count, clusters.Count);
        Assert.Equal(
            OnboardingData.Clusters.Select(cluster => (cluster.Id, cluster.Code, cluster.Family.ToString())),
            clusters.Select(cluster => (cluster.Id, cluster.Code, cluster.Family)));
    }

    [Fact]
    public async Task RecalculateAsync_ConcurrentCallsLeaveOneCompleteClusterSet()
    {
        var userId = await GetUserIdAsync();
        var expected = OnboardingData.CalculateUserClusters(
            OnboardingData.Questions.Select(question => question.Options[0].Id),
            topK: 5,
            threshold: 0.35);

        async Task RecalculateAsync()
        {
            await using var context = new AppDbContext(CreateDbOptions());
            await new UserClusterService(context).RecalculateAsync(userId);
        }

        await Task.WhenAll(RecalculateAsync(), RecalculateAsync());

        await using var verificationContext = new AppDbContext(CreateDbOptions());
        var persisted = await verificationContext.UserClusters
            .AsNoTracking()
            .Where(cluster => cluster.UserId == userId)
            .OrderBy(cluster => cluster.ClusterId)
            .Select(cluster => new { cluster.ClusterId, cluster.Score, cluster.IsPrimary })
            .ToListAsync();

        Assert.Equal(expected.Count, persisted.Count);
        Assert.Equal(
            expected.OrderBy(cluster => cluster.ClusterId)
                .Select(cluster => (cluster.ClusterId, (float)cluster.Score, cluster.IsPrimary)),
            persisted.Select(cluster => (cluster.ClusterId, cluster.Score, cluster.IsPrimary)));
    }

    [Fact]
    public async Task CreateTestUser_RollsBackUserAndAnswersWhenClusterReplacementFails()
    {
        await CreateRejectClusterInsertTriggerAsync();
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddDbContext<AppDbContext>(options =>
            options.UseNpgsql(_postgres.GetConnectionString()));
        services.AddIdentityCore<ApplicationUser>()
            .AddEntityFrameworkStores<AppDbContext>();

        await using var serviceProvider = services.BuildServiceProvider();
        await using var scope = serviceProvider.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["InternalAuth:ApiKey"] = "integration-test-key"
            })
            .Build();

        var controller = new TestUsersController(
            userManager,
            context,
            configuration,
            new UserClusterService(context))
        {
            ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext()
            }
        };
        controller.Request.Headers["X-Internal-Api-Key"] = "integration-test-key";

        var dto = new TestUserCreateDto
        {
            Email = "rollback-test@example.test",
            Password = "Qwerty123!",
            FirstName = "Rollback",
            LastName = "Test",
            Nickname = "@rollback-test",
            Answers = OnboardingData.Questions.ToDictionary(
                question => question.Id,
                question => new[] { question.Options[0].Id })
        };

        try
        {
            await Assert.ThrowsAsync<DbUpdateException>(() => controller.CreateTestUser(dto));
        }
        finally
        {
            await DropRejectClusterInsertTriggerAsync();
        }

        await using var verificationContext = new AppDbContext(CreateDbOptions());
        Assert.False(await verificationContext.Users
            .AnyAsync(user => user.Email == dto.Email));
        Assert.False(await verificationContext.OnboardingAnswers
            .AnyAsync(answer => answer.User.UserName == dto.Email));
    }

    [Fact]
    public async Task UpsertAnswersByIndex_RollsBackAnswersCompletionAndClustersWhenReplacementFails()
    {
        await CreateRejectClusterInsertTriggerAsync();
        var userId = await GetUserIdAsync();
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddDbContext<AppDbContext>(options =>
            options.UseNpgsql(_postgres.GetConnectionString()));
        services.AddIdentityCore<ApplicationUser>()
            .AddEntityFrameworkStores<AppDbContext>();

        await using var serviceProvider = services.BuildServiceProvider();
        await using var scope = serviceProvider.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var controller = new OnboardingController(
            userManager,
            context,
            new UserClusterService(context))
        {
            ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext
                {
                    User = new ClaimsPrincipal(new ClaimsIdentity(
                        [new Claim(ClaimTypes.NameIdentifier, userId)],
                        "integration-test"))
                }
            }
        };
        var payload = OnboardingData.Questions
            .Select((question, index) => new
            {
                Index = index + 1,
                OptionId = question.Options[1].Id
            })
            .ToDictionary(item => item.Index, item => new[] { item.OptionId });

        try
        {
            await Assert.ThrowsAsync<DbUpdateException>(
                () => controller.UpsertAnswersByIndex(payload));
        }
        finally
        {
            await DropRejectClusterInsertTriggerAsync();
        }

        await using var verificationContext = new AppDbContext(CreateDbOptions());
        var user = await verificationContext.Users
            .AsNoTracking()
            .SingleAsync(candidate => candidate.Id == userId);
        var answers = await verificationContext.OnboardingAnswers
            .AsNoTracking()
            .Where(answer => answer.UserId == userId)
            .ToDictionaryAsync(answer => answer.QuestionId, answer => answer.SelectedOptionIds);
        var clusters = await verificationContext.UserClusters
            .AsNoTracking()
            .Where(cluster => cluster.UserId == userId)
            .ToListAsync();

        Assert.True(user.IsOnboardingCompleted);
        foreach (var question in OnboardingData.Questions)
            Assert.Equal(question.Options[0].Id, Assert.Single(answers[question.Id]));
        var savedCluster = Assert.Single(clusters);
        Assert.Equal(1, savedCluster.ClusterId);
        Assert.Equal(0.75f, savedCluster.Score);
    }

    private DbContextOptions<AppDbContext> CreateDbOptions()
        => new DbContextOptionsBuilder<AppDbContext>()
            .UseNpgsql(_postgres.GetConnectionString())
            .Options;

    private async Task CreateRejectClusterInsertTriggerAsync()
    {
        await using var connection = new NpgsqlConnection(_postgres.GetConnectionString());
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand("""
            CREATE OR REPLACE FUNCTION reject_user_cluster_insert() RETURNS trigger AS $$
            BEGIN
                RAISE EXCEPTION 'forced cluster insert failure';
            END;
            $$ LANGUAGE plpgsql;

            DROP TRIGGER IF EXISTS reject_user_cluster_insert ON "UserClusters";
            CREATE TRIGGER reject_user_cluster_insert
            BEFORE INSERT ON "UserClusters"
            FOR EACH ROW EXECUTE FUNCTION reject_user_cluster_insert();
            """, connection);
        await command.ExecuteNonQueryAsync();
    }

    private async Task DropRejectClusterInsertTriggerAsync()
    {
        await using var connection = new NpgsqlConnection(_postgres.GetConnectionString());
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(
            """DROP TRIGGER IF EXISTS reject_user_cluster_insert ON "UserClusters";""",
            connection);
        await command.ExecuteNonQueryAsync();
    }

    private async Task<string> GetUserIdAsync()
    {
        await using var connection = new NpgsqlConnection(_postgres.GetConnectionString());
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(
            """SELECT "Id" FROM "AspNetUsers" WHERE "Email" = 'cluster-test@example.test'""",
            connection);

        return (string)(await command.ExecuteScalarAsync())!;
    }
}
