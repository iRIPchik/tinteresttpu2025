using System.Data.Common;
using System.Data;
using System.Diagnostics;
using System.Globalization;
using System.Security.Claims;
using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Npgsql;
using Testcontainers.PostgreSql;
using TInterestAPI.Data;
using TInterestAPI.Services;
using Xunit;
using Xunit.Abstractions;

namespace TInterestAPI.Tests;

public sealed class MatchingControllerIntegrationTests : IAsyncLifetime
{
    private const int SyntheticCandidateCount = 250;
    private readonly PostgreSqlContainer _postgres = new PostgreSqlBuilder()
        .WithImage("postgres:16-alpine")
        .Build();
    private readonly QueryCounterInterceptor _queryCounter = new();
    private readonly ITestOutputHelper _output;
    private string _currentUserId = string.Empty;

    public MatchingControllerIntegrationTests(ITestOutputHelper output)
    {
        _output = output;
    }

    public async Task InitializeAsync()
    {
        await _postgres.StartAsync();
        await using var context = new AppDbContext(CreateDbOptions());
        await context.Database.MigrateAsync();

        _currentUserId = Guid.NewGuid().ToString();
        var users = Enumerable.Range(0, SyntheticCandidateCount + 1)
            .Select(index => new ApplicationUser
            {
                Id = index == 0 ? _currentUserId : Guid.NewGuid().ToString(),
                UserName = $"synthetic-{index}@example.test",
                NormalizedUserName = $"SYNTHETIC-{index}@EXAMPLE.TEST",
                Email = $"synthetic-{index}@example.test",
                NormalizedEmail = $"SYNTHETIC-{index}@EXAMPLE.TEST",
                FirstName = $"Synthetic{index}",
                LastName = "Candidate",
                Nickname = $"@synthetic-{index}",
                IsOnboardingCompleted = true
            })
            .ToArray();

        context.Users.AddRange(users);
        context.OnboardingAnswers.AddRange(users.SelectMany(user =>
            OnboardingData.Questions.Select(question => new OnboardingAnswer
            {
                UserId = user.Id,
                QuestionId = question.Id,
                SelectedOptionIds = [question.Options[0].Id],
                AnsweredAt = DateTime.UtcNow
            })));
        context.UserClusters.AddRange(users.Select(user => new UserCluster
        {
            UserId = user.Id,
            ClusterId = 1,
            Score = 0.9f,
            IsPrimary = true,
            UpdatedAt = DateTime.UtcNow
        }));

        await context.SaveChangesAsync();
    }

    public async Task DisposeAsync()
    {
        await _postgres.DisposeAsync();
    }

    [Fact]
    public async Task GetFeedByClusters_ReturnsContractShapeAndRecordsSyntheticBaseline()
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddDbContext<AppDbContext>(options =>
            options.UseNpgsql(_postgres.GetConnectionString())
                .AddInterceptors(_queryCounter));
        services.AddIdentityCore<ApplicationUser>()
            .AddEntityFrameworkStores<AppDbContext>();
        services.AddDistributedMemoryCache();

        await using var serviceProvider = services.BuildServiceProvider();
        await using var scope = serviceProvider.CreateAsyncScope();
        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var controller = new MatchingController(
            userManager,
            context,
            scope.ServiceProvider.GetRequiredService<ILogger<MatchingController>>(),
            scope.ServiceProvider.GetRequiredService<IDistributedCache>())
        {
            ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext
                {
                    User = new ClaimsPrincipal(new ClaimsIdentity(
                        [new Claim(ClaimTypes.NameIdentifier, _currentUserId)],
                        "integration-test"))
                }
            }
        };

        var timingsMs = new List<double>();
        var queryCounts = new List<int>();
        JsonDocument? responseDocument = null;

        const int warmupIterations = 3;
        const int measuredIterations = 20;
        for (var iteration = 0; iteration < warmupIterations + measuredIterations; iteration++)
        {
            _queryCounter.Reset();
            var stopwatch = Stopwatch.StartNew();
            var result = await controller.GetFeedByClusters(count: 20);
            stopwatch.Stop();

            var ok = Assert.IsType<OkObjectResult>(result);
            responseDocument?.Dispose();
            responseDocument = JsonDocument.Parse(JsonSerializer.Serialize(ok.Value));
            if (iteration >= warmupIterations)
            {
                timingsMs.Add(stopwatch.Elapsed.TotalMilliseconds);
                queryCounts.Add(_queryCounter.Count);
            }
        }

        using (responseDocument)
        {
            var root = responseDocument!.RootElement;
            Assert.True(root.TryGetProperty("items", out var items));
            Assert.Equal(20, items.GetArrayLength());
            Assert.True(root.TryGetProperty("nextCursor", out var nextCursor));
            Assert.Equal(JsonValueKind.String, nextCursor.ValueKind);
        }

        var sortedTimings = timingsMs.Order().ToArray();
        var p95Index = (int)Math.Ceiling(sortedTimings.Length * 0.95) - 1;
        _output.WriteLine(
            "Synthetic matching baseline: candidates={0}, queriesPerRequest={1}, " +
            "medianMs={2:F2}, p95Ms={3:F2}, samples={4}",
            SyntheticCandidateCount,
            string.Join(",", queryCounts),
            (sortedTimings[(sortedTimings.Length - 1) / 2] +
                sortedTimings[sortedTimings.Length / 2]) / 2,
            sortedTimings[p95Index],
            sortedTimings.Length);

        var rankingQuery = Assert.IsType<CapturedQuery>(_queryCounter.LastRankingQuery);
        await context.Database.OpenConnectionAsync();
        try
        {
            await using var explainCommand = context.Database.GetDbConnection().CreateCommand();
            explainCommand.CommandText =
                $"EXPLAIN (ANALYZE, BUFFERS, FORMAT TEXT) {rankingQuery.CommandText}";

            foreach (var capturedParameter in rankingQuery.Parameters)
            {
                var parameter = explainCommand.CreateParameter();
                parameter.ParameterName = capturedParameter.Name;
                parameter.Value = capturedParameter.Value ?? DBNull.Value;
                parameter.DbType = capturedParameter.DbType;
                explainCommand.Parameters.Add(parameter);
            }

            var planLines = new List<string>();
            await using var planReader = await explainCommand.ExecuteReaderAsync();
            while (await planReader.ReadAsync())
                planLines.Add(planReader.GetString(0));

            var planSummary = planLines.Where(line =>
                line.Contains("Execution Time", StringComparison.Ordinal) ||
                line.Contains("Planning Time", StringComparison.Ordinal) ||
                line.Contains("Seq Scan", StringComparison.Ordinal) ||
                line.Contains("Index Scan", StringComparison.Ordinal) ||
                line.Contains("Index Only Scan", StringComparison.Ordinal) ||
                line.Contains("Sort Method", StringComparison.Ordinal));
            _output.WriteLine("Synthetic PostgreSQL ranking plan: {0}", string.Join(" | ", planSummary));
        }
        finally
        {
            await context.Database.CloseConnectionAsync();
        }
    }

    [Fact]
    public async Task GetFeedByClusters_ExcludesUsersWithIncompleteOnboarding()
    {
        const string incompleteUserId = "zzzzzzzz-zzzz-zzzz-zzzz-zzzzzzzzzzzz";
        await using (var seedContext = new AppDbContext(CreateDbOptions()))
        {
            seedContext.Users.Add(new ApplicationUser
            {
                Id = incompleteUserId,
                UserName = "incomplete@example.test",
                NormalizedUserName = "INCOMPLETE@EXAMPLE.TEST",
                Email = "incomplete@example.test",
                NormalizedEmail = "INCOMPLETE@EXAMPLE.TEST",
                FirstName = "Incomplete",
                LastName = "Candidate",
                Nickname = "@incomplete",
                IsOnboardingCompleted = false
            });
            seedContext.UserClusters.Add(new UserCluster
            {
                UserId = incompleteUserId,
                ClusterId = 1,
                Score = 0.9f,
                IsPrimary = true,
                UpdatedAt = DateTime.UtcNow
            });
            await seedContext.SaveChangesAsync();
        }

        var services = new ServiceCollection();
        services.AddLogging();
        services.AddDbContext<AppDbContext>(options =>
            options.UseNpgsql(_postgres.GetConnectionString()));
        services.AddIdentityCore<ApplicationUser>()
            .AddEntityFrameworkStores<AppDbContext>();
        services.AddDistributedMemoryCache();

        await using var serviceProvider = services.BuildServiceProvider();
        await using var scope = serviceProvider.CreateAsyncScope();
        var controller = new MatchingController(
            scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>(),
            scope.ServiceProvider.GetRequiredService<AppDbContext>(),
            scope.ServiceProvider.GetRequiredService<ILogger<MatchingController>>(),
            scope.ServiceProvider.GetRequiredService<IDistributedCache>())
        {
            ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext
                {
                    User = new ClaimsPrincipal(new ClaimsIdentity(
                        [new Claim(ClaimTypes.NameIdentifier, _currentUserId)],
                        "integration-test"))
                }
            }
        };

        var result = Assert.IsType<OkObjectResult>(
            await controller.GetFeedByClusters(count: 20));
        using var document = JsonDocument.Parse(JsonSerializer.Serialize(result.Value));
        var returnedIds = document.RootElement.GetProperty("items")
            .EnumerateArray()
            .Select(item => GetJsonString(item, "Id", "id"))
            .ToArray();

        Assert.DoesNotContain(incompleteUserId, returnedIds);
    }

    [Fact]
    public async Task GetFeedByClusters_RejectsMalformedCursor()
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddDbContext<AppDbContext>(options =>
            options.UseNpgsql(_postgres.GetConnectionString()));
        services.AddIdentityCore<ApplicationUser>()
            .AddEntityFrameworkStores<AppDbContext>();
        services.AddDistributedMemoryCache();

        await using var serviceProvider = services.BuildServiceProvider();
        await using var scope = serviceProvider.CreateAsyncScope();
        var controller = new MatchingController(
            scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>(),
            scope.ServiceProvider.GetRequiredService<AppDbContext>(),
            scope.ServiceProvider.GetRequiredService<ILogger<MatchingController>>(),
            scope.ServiceProvider.GetRequiredService<IDistributedCache>())
        {
            ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext
                {
                    User = new ClaimsPrincipal(new ClaimsIdentity(
                        [new Claim(ClaimTypes.NameIdentifier, _currentUserId)],
                        "integration-test"))
                }
            }
        };

        var result = await controller.GetFeedByClusters(cursor: "not-a-valid-cursor");

        Assert.IsType<BadRequestObjectResult>(result);
    }

    [Fact]
    public async Task GetBatch_ReturnsUniqueCandidatesWithinRequestedBound()
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddDbContext<AppDbContext>(options =>
            options.UseNpgsql(_postgres.GetConnectionString())
                .AddInterceptors(_queryCounter));
        services.AddIdentityCore<ApplicationUser>()
            .AddEntityFrameworkStores<AppDbContext>();
        services.AddDistributedMemoryCache();

        await using var serviceProvider = services.BuildServiceProvider();
        await using var scope = serviceProvider.CreateAsyncScope();
        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var controller = new MatchingController(
            userManager,
            context,
            scope.ServiceProvider.GetRequiredService<ILogger<MatchingController>>(),
            scope.ServiceProvider.GetRequiredService<IDistributedCache>())
        {
            ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext
                {
                    User = new ClaimsPrincipal(new ClaimsIdentity(
                        [new Claim(ClaimTypes.NameIdentifier, _currentUserId)],
                        "integration-test"))
                }
            }
        };

        _queryCounter.Reset();
        var result = await controller.GetBatch(count: 30);

        var ok = Assert.IsType<OkObjectResult>(result);
        var document = JsonDocument.Parse(JsonSerializer.Serialize(ok.Value));
        var items = document.RootElement;
        Assert.Equal(30, items.GetArrayLength());
        var firstIds = items.EnumerateArray()
            .Select(item => GetJsonString(item, "Id", "id"))
            .ToArray();
        Assert.All(firstIds, id => Assert.False(string.IsNullOrWhiteSpace(id)));
        Assert.Equal(firstIds.Length, firstIds.Distinct(StringComparer.Ordinal).Count());
        Assert.Equal(2, _queryCounter.AnswerQueryCount);

        var sessionId = controller.Response.Headers["X-Match-Session"].ToString();
        Assert.False(string.IsNullOrWhiteSpace(sessionId));

        var secondResult = await controller.GetBatch(count: 30, sessionId: sessionId);
        var secondOk = Assert.IsType<OkObjectResult>(secondResult);
        using var secondDocument = JsonDocument.Parse(JsonSerializer.Serialize(secondOk.Value));
        var secondIds = secondDocument.RootElement.EnumerateArray()
            .Select(item => GetJsonString(item, "Id", "id"))
            .ToArray();
        Assert.Equal(30, secondIds.Length);
        Assert.Equal(secondIds.Length, secondIds.Distinct(StringComparer.Ordinal).Count());
        Assert.Empty(firstIds.Intersect(secondIds, StringComparer.Ordinal));
        Assert.InRange(_queryCounter.Count, 2, 24);
    }

    [Fact]
    public async Task GetBatch_LowersThresholdWhenOnlyZeroScoreCandidatesRemain()
    {
        await using (var seedContext = new AppDbContext(CreateDbOptions()))
        {
            var candidates = await seedContext.OnboardingAnswers
                .Where(answer => answer.UserId != _currentUserId)
                .ToListAsync();

            foreach (var answer in candidates)
            {
                var question = OnboardingData.Questions.Single(item => item.Id == answer.QuestionId);
                answer.SelectedOptionIds = [question.Options.Skip(1).First().Id];
            }

            await seedContext.SaveChangesAsync();
        }

        var services = new ServiceCollection();
        services.AddLogging();
        services.AddDbContext<AppDbContext>(options => options.UseNpgsql(_postgres.GetConnectionString()));
        services.AddIdentityCore<ApplicationUser>().AddEntityFrameworkStores<AppDbContext>();
        services.AddDistributedMemoryCache();

        await using var serviceProvider = services.BuildServiceProvider();
        await using var scope = serviceProvider.CreateAsyncScope();
        var controller = new MatchingController(
            scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>(),
            scope.ServiceProvider.GetRequiredService<AppDbContext>(),
            scope.ServiceProvider.GetRequiredService<ILogger<MatchingController>>(),
            scope.ServiceProvider.GetRequiredService<IDistributedCache>())
        {
            ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext
                {
                    User = new ClaimsPrincipal(new ClaimsIdentity(
                        [new Claim(ClaimTypes.NameIdentifier, _currentUserId)],
                        "integration-test"))
                }
            }
        };

        var result = Assert.IsType<OkObjectResult>(await controller.GetBatch(count: 5));
        using var document = JsonDocument.Parse(JsonSerializer.Serialize(result.Value));
        var items = document.RootElement;

        Assert.Equal(5, items.GetArrayLength());
        Assert.All(items.EnumerateArray(), item =>
            Assert.Equal(0, item.GetProperty("MatchPercentage").GetInt32()));
    }

    [Fact]
    public async Task GetBatch_RejectsCurrentUserWithoutClusters()
    {
        await using (var seedContext = new AppDbContext(CreateDbOptions()))
        {
            var ownClusters = await seedContext.UserClusters
                .Where(cluster => cluster.UserId == _currentUserId)
                .ToListAsync();
            seedContext.UserClusters.RemoveRange(ownClusters);
            await seedContext.SaveChangesAsync();
        }

        var services = new ServiceCollection();
        services.AddLogging();
        services.AddDbContext<AppDbContext>(options =>
            options.UseNpgsql(_postgres.GetConnectionString()));
        services.AddIdentityCore<ApplicationUser>()
            .AddEntityFrameworkStores<AppDbContext>();
        services.AddDistributedMemoryCache();

        await using var serviceProvider = services.BuildServiceProvider();
        await using var scope = serviceProvider.CreateAsyncScope();
        var controller = new MatchingController(
            scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>(),
            scope.ServiceProvider.GetRequiredService<AppDbContext>(),
            scope.ServiceProvider.GetRequiredService<ILogger<MatchingController>>(),
            scope.ServiceProvider.GetRequiredService<IDistributedCache>())
        {
            ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext
                {
                    User = new ClaimsPrincipal(new ClaimsIdentity(
                        [new Claim(ClaimTypes.NameIdentifier, _currentUserId)],
                        "integration-test"))
                }
            }
        };

        var result = await controller.GetBatch(count: 5);

        Assert.IsType<BadRequestObjectResult>(result);
    }

    [Fact]
    public async Task RankingQuery_PreservesBatchAndFeedExclusionDifferences()
    {
        string CandidateAt(int index)
        {
            using var context = new AppDbContext(CreateDbOptions());
            return context.Users.AsNoTracking()
                .Where(user => user.UserName == $"synthetic-{index}@example.test")
                .Select(user => user.Id)
                .Single();
        }

        var recentlyViewedId = CandidateAt(1);
        var likedId = CandidateAt(2);
        var dislikedId = CandidateAt(3);
        var blockedId = CandidateAt(4);
        var reverseBlockedId = CandidateAt(5);

        await using (var seedContext = new AppDbContext(CreateDbOptions()))
        {
            seedContext.ProfileViews.Add(new ProfileView
            {
                ViewerId = _currentUserId,
                ViewedId = recentlyViewedId,
                ViewedAt = DateTime.UtcNow.AddDays(-1)
            });
            seedContext.Likes.AddRange(
                new Like { FromUserId = _currentUserId, ToUserId = likedId },
                new Like { FromUserId = _currentUserId, ToUserId = dislikedId, IsDislike = true });
            seedContext.UserBlocks.AddRange(
                new UserBlock { BlockerId = _currentUserId, BlockedId = blockedId },
                new UserBlock { BlockerId = reverseBlockedId, BlockedId = _currentUserId });
            await seedContext.SaveChangesAsync();
        }

        await using var queryContext = new AppDbContext(CreateDbOptions());
        var query = new MatchingRankingQueryService(queryContext);
        var batch = await query.RankAsync(new MatchingRankingRequest(
            CurrentUserId: _currentUserId,
            MyClusterIds: [1],
            Mode: MatchingRankingMode.Batch,
            Limit: SyntheticCandidateCount,
            ViewedSince: DateTime.UtcNow.AddDays(-30)));
        var feed = await query.RankAsync(new MatchingRankingRequest(
            CurrentUserId: _currentUserId,
            MyClusterIds: [1],
            Mode: MatchingRankingMode.Feed,
            Limit: SyntheticCandidateCount));

        var batchIds = batch.Select(row => row.Id).ToHashSet(StringComparer.Ordinal);
        var feedIds = feed.Select(row => row.Id).ToHashSet(StringComparer.Ordinal);

        var persistedDislike = await queryContext.Likes.AsNoTracking()
            .Where(like => like.FromUserId == _currentUserId && like.ToUserId == dislikedId)
            .Select(like => like.IsDislike)
            .SingleAsync();
        Assert.True(persistedDislike);

        Assert.DoesNotContain(recentlyViewedId, batchIds);
        Assert.Contains(recentlyViewedId, feedIds);
        Assert.DoesNotContain(likedId, batchIds);
        Assert.Contains(likedId, feedIds);
        Assert.DoesNotContain(dislikedId, batchIds);
        Assert.DoesNotContain(dislikedId, feedIds);
        Assert.DoesNotContain(blockedId, batchIds);
        Assert.DoesNotContain(blockedId, feedIds);
        Assert.DoesNotContain(reverseBlockedId, batchIds);
        Assert.DoesNotContain(reverseBlockedId, feedIds);
    }

    [Fact]
    public async Task RankingQuery_KeysetCursorHasStableOrderWithoutDuplicates()
    {
        await using var context = new AppDbContext(CreateDbOptions());
        var query = new MatchingRankingQueryService(context);

        var firstPage = await query.RankAsync(new MatchingRankingRequest(
            CurrentUserId: _currentUserId,
            MyClusterIds: [1],
            Mode: MatchingRankingMode.Feed,
            Limit: 10));
        Assert.NotEmpty(firstPage);
        var last = firstPage[^1];

        await using (var mutationContext = new AppDbContext(CreateDbOptions()))
        {
            var insertedId = Guid.NewGuid().ToString();
            mutationContext.Users.Add(new ApplicationUser
            {
                Id = insertedId,
                UserName = "cursor-mutation@example.test",
                NormalizedUserName = "CURSOR-MUTATION@EXAMPLE.TEST",
                Email = "cursor-mutation@example.test",
                NormalizedEmail = "CURSOR-MUTATION@EXAMPLE.TEST",
                FirstName = "Cursor",
                LastName = "Mutation",
                Nickname = "@cursor-mutation",
                IsOnboardingCompleted = true
            });
            mutationContext.UserClusters.Add(new UserCluster
            {
                UserId = insertedId,
                ClusterId = 1,
                Score = 1.0f,
                IsPrimary = true,
                UpdatedAt = DateTime.UtcNow
            });
            await mutationContext.SaveChangesAsync();
        }

        var secondPage = await query.RankAsync(new MatchingRankingRequest(
            CurrentUserId: _currentUserId,
            MyClusterIds: [1],
            Mode: MatchingRankingMode.Feed,
            Limit: 10,
            Cursor: new MatchingRankingCursor(
                QueryHit: last.qh,
                PrimaryHit: last.hp,
                OverlapWeight: last.OverlapWeight,
                OverlapCount: last.OverlapCount,
                Id: last.Id)));

        var firstIds = firstPage.Select(row => row.Id).ToHashSet(StringComparer.Ordinal);
        var secondIds = secondPage.Select(row => row.Id).ToHashSet(StringComparer.Ordinal);
        Assert.Empty(firstIds.Intersect(secondIds, StringComparer.Ordinal));
        Assert.Equal(secondPage.Count, secondIds.Count);

        var combined = firstPage.Concat(secondPage).ToArray();
        for (var index = 1; index < combined.Length; index++)
        {
            var previous = combined[index - 1];
            var current = combined[index];
            var previousKey = (previous.qh, previous.hp, previous.OverlapWeight, previous.OverlapCount, previous.Id);
            var currentKey = (current.qh, current.hp, current.OverlapWeight, current.OverlapCount, current.Id);
            Assert.True(previousKey.CompareTo(currentKey) > 0, $"Unstable order at {index}: {previous.Id} -> {current.Id}");
        }
    }

    [Fact]
    public async Task RankingQuery_ReturnsEmptyFeedForNonMatchingFilter()
    {
        await using var context = new AppDbContext(CreateDbOptions());
        var query = new MatchingRankingQueryService(context);

        var result = await query.RankAsync(new MatchingRankingRequest(
            CurrentUserId: _currentUserId,
            MyClusterIds: [1],
            Mode: MatchingRankingMode.Feed,
            Limit: 20,
            City: "city-that-does-not-exist"));

        Assert.Empty(result);
    }

    [Fact]
    public async Task RankingQuery_IncludesCandidateWithoutClustersWithZeroOverlap()
    {
        var candidateId = Guid.NewGuid().ToString();
        await using (var seedContext = new AppDbContext(CreateDbOptions()))
        {
            seedContext.Users.Add(new ApplicationUser
            {
                Id = candidateId,
                UserName = "no-clusters@example.test",
                NormalizedUserName = "NO-CLUSTERS@EXAMPLE.TEST",
                Email = "no-clusters@example.test",
                NormalizedEmail = "NO-CLUSTERS@EXAMPLE.TEST",
                FirstName = "No",
                LastName = "Clusters",
                Nickname = "@no-clusters",
                IsOnboardingCompleted = true
            });
            await seedContext.SaveChangesAsync();
        }

        await using var context = new AppDbContext(CreateDbOptions());
        var query = new MatchingRankingQueryService(context);
        var result = await query.RankAsync(new MatchingRankingRequest(
            CurrentUserId: _currentUserId,
            MyClusterIds: [1],
            Mode: MatchingRankingMode.Feed,
            Limit: SyntheticCandidateCount + 1));

        var row = Assert.Single(result, item => item.Id == candidateId);
        Assert.Equal(0, row.OverlapCount);
        Assert.Equal(0d, row.OverlapWeight);
        Assert.False(row.HitsPrimary);
    }

    [Fact]
    public async Task MatchingRanking_RecordsComparableLegacyAndCurrentExplainPlans()
    {
        await using var context = new AppDbContext(
            new DbContextOptionsBuilder<AppDbContext>()
                .UseNpgsql(_postgres.GetConnectionString())
                .AddInterceptors(_queryCounter)
                .Options);
        var ranking = new MatchingRankingQueryService(context);

        _queryCounter.Reset();
        await ranking.RankAsync(new MatchingRankingRequest(
            CurrentUserId: _currentUserId,
            MyClusterIds: [1],
            Mode: MatchingRankingMode.Batch,
            Limit: 60,
            ViewedSince: DateTime.UtcNow.AddDays(-30)));

        var currentQuery = Assert.IsType<CapturedQuery>(_queryCounter.LastRankingQuery);
        var legacyQuery = BuildLegacyBatchRankingSql(_currentUserId, [1], 60, DateTime.UtcNow.AddDays(-30));

        var legacyTimings = new List<double>();
        var currentTimings = new List<double>();
        string? legacyPlan = null;
        string? currentPlan = null;
        const int warmupIterations = 3;
        const int measuredIterations = 20;

        await context.Database.OpenConnectionAsync();
        try
        {
            for (var iteration = 0; iteration < warmupIterations + measuredIterations; iteration++)
            {
                legacyPlan = await ExplainAsync(
                    context.Database.GetDbConnection(),
                    legacyQuery.CommandText,
                    legacyQuery.Parameters);
                currentPlan = await ExplainAsync(
                    context.Database.GetDbConnection(),
                    currentQuery.CommandText,
                    currentQuery.Parameters);

                if (iteration >= warmupIterations)
                {
                    legacyTimings.Add(ReadExecutionTimeMs(legacyPlan));
                    currentTimings.Add(ReadExecutionTimeMs(currentPlan));
                }
            }

            _output.WriteLine(
                "Synthetic ranking comparison: candidates={0}, legacy median/p95={1:F3}/{2:F3}ms, " +
                "current median/p95={3:F3}/{4:F3}ms, samples={5}",
                SyntheticCandidateCount,
                Median(legacyTimings),
                P95(legacyTimings),
                Median(currentTimings),
                P95(currentTimings),
                measuredIterations);
            _output.WriteLine("Legacy ranking plan: {0}", SummarizePlan(legacyPlan!));
            _output.WriteLine("Current ranking plan: {0}", SummarizePlan(currentPlan!));

            Assert.Contains("Execution Time", currentPlan, StringComparison.Ordinal);
            Assert.Contains("Execution Time", legacyPlan, StringComparison.Ordinal);
        }
        finally
        {
            await context.Database.CloseConnectionAsync();
        }
    }

    private static string? GetJsonString(JsonElement element, params string[] propertyNames)
    {
        foreach (var propertyName in propertyNames)
        {
            if (element.TryGetProperty(propertyName, out var property))
                return property.GetString();
        }

        throw new KeyNotFoundException(
            $"None of the properties [{string.Join(", ", propertyNames)}] exists in {element}");
    }

    private DbContextOptions<AppDbContext> CreateDbOptions()
        => new DbContextOptionsBuilder<AppDbContext>()
            .UseNpgsql(_postgres.GetConnectionString())
            .Options;

    private static CapturedQuery BuildLegacyBatchRankingSql(
        string currentUserId,
        int[] myClusterIds,
        int limit,
        DateTime viewedSince)
    {
        const string commandText = """
WITH my AS (
    SELECT uc."ClusterId", uc."Score", uc."IsPrimary"
    FROM "UserClusters" uc
    WHERE uc."UserId" = @currentUserId
      AND uc."ClusterId" = ANY (@myClusterIds)
),
cand_cluster AS (
    SELECT (uc."UserId")::text AS "Id",
           COUNT(*)::int AS "OverlapCount",
           SUM(LEAST(uc."Score", my."Score"))::double precision AS "OverlapWeight",
           BOOL_OR(my."IsPrimary") AS "HitsPrimary"
    FROM "UserClusters" uc
    JOIN my ON my."ClusterId" = uc."ClusterId"
    WHERE uc."UserId" <> @currentUserId
    GROUP BY uc."UserId"
),
cand_rank AS (
    SELECT (u."Id")::text AS "Id",
           COALESCE(cc."OverlapWeight", 0)::double precision AS "OverlapWeight",
           COALESCE(cc."OverlapCount", 0)::int AS "OverlapCount",
           COALESCE(cc."HitsPrimary", FALSE) AS "HitsPrimary"
    FROM "AspNetUsers" u
    LEFT JOIN cand_cluster cc ON (u."Id")::text = cc."Id"
    WHERE u."IsOnboardingCompleted" = TRUE
      AND (u."Id")::text <> @currentUserId
      AND NOT ((u."Id")::text = ANY (@excludeIds))
      AND NOT EXISTS (
          SELECT 1 FROM "ProfileViews" p
          WHERE p."ViewerId" = @currentUserId
            AND p."ViewedAt" >= @viewedSince
            AND p."ViewedId" = u."Id"
      )
      AND NOT EXISTS (
          SELECT 1 FROM "Likes" l
          WHERE l."FromUserId" = @currentUserId
            AND l."ToUserId" = u."Id"
            AND l."IsDislike" = FALSE
      )
      AND NOT EXISTS (
          SELECT 1 FROM "Likes" l
          WHERE l."FromUserId" = @currentUserId
            AND l."ToUserId" = u."Id"
            AND l."IsDislike" = TRUE
      )
      AND NOT EXISTS (
          SELECT 1 FROM "UserBlocks" b
          WHERE (b."BlockerId" = @currentUserId AND b."BlockedId" = u."Id")
             OR (b."BlockerId" = u."Id" AND b."BlockedId" = @currentUserId)
      )
)
SELECT "Id", "OverlapWeight", "OverlapCount", "HitsPrimary"
FROM cand_rank
ORDER BY "HitsPrimary" DESC, "OverlapWeight" DESC, "OverlapCount" DESC, "Id"
LIMIT @limit;
""";
        return new CapturedQuery(
            commandText,
            [
                new CapturedParameter("currentUserId", currentUserId, DbType.String),
                new CapturedParameter("myClusterIds", myClusterIds, DbType.Object),
                new CapturedParameter("excludeIds", Array.Empty<string>(), DbType.Object),
                new CapturedParameter("viewedSince", viewedSince, DbType.DateTime),
                new CapturedParameter("limit", limit, DbType.Int32)
            ]);
    }

    private static async Task<string> ExplainAsync(
        System.Data.Common.DbConnection connection,
        string query,
        IReadOnlyList<CapturedParameter> parameters)
    {
        await using var command = connection.CreateCommand();
        command.CommandText = $"EXPLAIN (ANALYZE, BUFFERS, FORMAT TEXT) {query}";
        foreach (var captured in parameters)
        {
            var parameter = command.CreateParameter();
            parameter.ParameterName = captured.Name;
            parameter.Value = captured.Value ?? DBNull.Value;
            if (parameter is NpgsqlParameter npgsqlParameter)
            {
                npgsqlParameter.DbType = captured.DbType;
                if (captured.Value is int[])
                    npgsqlParameter.NpgsqlDbType = NpgsqlTypes.NpgsqlDbType.Array | NpgsqlTypes.NpgsqlDbType.Integer;
                else if (captured.Value is string[])
                    npgsqlParameter.NpgsqlDbType = NpgsqlTypes.NpgsqlDbType.Array | NpgsqlTypes.NpgsqlDbType.Text;
            }
            else
            {
                parameter.DbType = captured.DbType;
            }
            command.Parameters.Add(parameter);
        }

        var lines = new List<string>();
        await using var reader = await command.ExecuteReaderAsync();
        while (await reader.ReadAsync())
            lines.Add(reader.GetString(0));
        return string.Join(Environment.NewLine, lines);
    }

    private static string SummarizePlan(string plan)
        => string.Join(
            " | ",
            plan.Split(Environment.NewLine, StringSplitOptions.RemoveEmptyEntries)
                .Where(line =>
                    line.Contains("Execution Time", StringComparison.Ordinal) ||
                    line.Contains("Planning Time", StringComparison.Ordinal) ||
                    line.Contains("Seq Scan", StringComparison.Ordinal) ||
                    line.Contains("Index Scan", StringComparison.Ordinal) ||
                    line.Contains("Index Only Scan", StringComparison.Ordinal) ||
                    line.Contains("Sort Method", StringComparison.Ordinal)));

    private static double ReadExecutionTimeMs(string plan)
    {
        var line = plan.Split(Environment.NewLine, StringSplitOptions.RemoveEmptyEntries)
            .Single(item => item.TrimStart().StartsWith("Execution Time:", StringComparison.Ordinal));
        var value = line.Trim().Split(' ', StringSplitOptions.RemoveEmptyEntries)[2];
        return double.Parse(value, CultureInfo.InvariantCulture);
    }

    private static double Median(IEnumerable<double> values)
    {
        var sorted = values.Order().ToArray();
        var middle = sorted.Length / 2;
        return sorted.Length % 2 == 0
            ? (sorted[middle - 1] + sorted[middle]) / 2
            : sorted[middle];
    }

    private static double P95(IEnumerable<double> values)
    {
        var sorted = values.Order().ToArray();
        return sorted[(int)Math.Ceiling(sorted.Length * 0.95) - 1];
    }

    private sealed class QueryCounterInterceptor : DbCommandInterceptor
    {
        private int _count;
        private int _answerQueryCount;

        public int Count => Volatile.Read(ref _count);
        public CapturedQuery? LastRankingQuery { get; private set; }
        public int AnswerQueryCount => Volatile.Read(ref _answerQueryCount);

        public void Reset()
        {
            Interlocked.Exchange(ref _count, 0);
            Interlocked.Exchange(ref _answerQueryCount, 0);
        }

        public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(
            DbCommand command,
            CommandEventData eventData,
            InterceptionResult<DbDataReader> result,
            CancellationToken cancellationToken = default)
        {
            Interlocked.Increment(ref _count);
            if (command.CommandText.Contains(@"""OnboardingAnswers""", StringComparison.Ordinal) &&
                !command.CommandText.Contains("cand_filtered", StringComparison.Ordinal))
                Interlocked.Increment(ref _answerQueryCount);
            if (command.CommandText.Contains("cand_cluster", StringComparison.Ordinal))
            {
                LastRankingQuery = new CapturedQuery(
                    command.CommandText,
                    command.Parameters
                        .Cast<DbParameter>()
                        .Select(parameter => new CapturedParameter(
                            parameter.ParameterName,
                            parameter.Value,
                            parameter.DbType))
                        .ToArray());
            }
            return base.ReaderExecutingAsync(command, eventData, result, cancellationToken);
        }

        public override ValueTask<InterceptionResult<int>> NonQueryExecutingAsync(
            DbCommand command,
            CommandEventData eventData,
            InterceptionResult<int> result,
            CancellationToken cancellationToken = default)
        {
            Interlocked.Increment(ref _count);
            return base.NonQueryExecutingAsync(command, eventData, result, cancellationToken);
        }
    }

    private sealed record CapturedQuery(
        string CommandText,
        IReadOnlyList<CapturedParameter> Parameters);

    private sealed record CapturedParameter(string Name, object? Value, DbType DbType);
}
