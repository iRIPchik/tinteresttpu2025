using System.Net;
using System.Text;
using AgentSandbox.Models;
using Xunit;

namespace AgentSandbox.Tests;

public sealed class AgentModelTests
{
    [Fact]
    public async Task DecideAsync_UsesStructuredJsonAndReturnsValidatedDecision()
    {
        var handler = new RecordingHandler("""
            {"choices":[{"message":{"content":"{\"decision\":\"like\",\"reason_code\":\"shared_interests\"}"}}],"usage":{"prompt_tokens":40,"completion_tokens":12}}
            """);
        using var client = new HttpClient(handler);
        var budget = new TokenBudget(10_000);
        var model = CreateModel(client, budget);

        var result = await model.DecideAsync(Input(), CancellationToken.None);

        Assert.Equal(ModelDecision.Like, result.Decision);
        Assert.Equal("shared_interests", result.ReasonCode);
        Assert.False(result.UsedFallback);
        Assert.Equal(52, budget.Used);
        Assert.Equal("test-model", handler.Model);
        Assert.Equal("test-key", handler.Authorization);
        Assert.DoesNotContain("score", handler.UserMessage, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("private_preferences", handler.UserMessage);
    }

    [Fact]
    public async Task DecideAsync_UsesConservativeFallbackForInvalidModelJson()
    {
        var handler = new RecordingHandler("""
            {"choices":[{"message":{"content":"{\"decision\":\"execute\",\"reason_code\":\"bad\"}"}}]}
            """);
        using var client = new HttpClient(handler);
        var model = CreateModel(client, new TokenBudget(10_000));

        var result = await model.DecideAsync(Input(), CancellationToken.None);

        Assert.Equal(ModelDecision.NoAction, result.Decision);
        Assert.True(result.UsedFallback);
        Assert.Equal("invalid_model_response", result.ReasonCode);
        Assert.Equal(2, handler.RequestCount);
    }

    [Fact]
    public async Task GenerateMessageAsync_RepairsFirstIncompleteReplyAndValidatesContentParts()
    {
        using var client = new HttpClient(new RepairHandler());
        var budget = new TokenBudget(10_000);
        var result = await CreateModel(client, budget).GenerateMessageAsync(Input(), CancellationToken.None);
        Assert.False(result.UsedFallback);
        Assert.Equal("Привет!", result.MessageText);
        Assert.Equal(160, budget.Used);
    }

    [Theory]
    [InlineData("no_action", false)]
    [InlineData("0", true)]
    public async Task DecideAsync_OnlyAcceptsDecisionNamesFromContract(string name, bool fallback)
    {
        var content = System.Text.Json.JsonSerializer.Serialize(new { decision = name, reason_code = "pass" });
        var body = System.Text.Json.JsonSerializer.Serialize(new { choices = new[] { new { message = new { content } } } });
        using var client = new HttpClient(new RecordingHandler(body));
        var model = CreateModel(client, new TokenBudget(10_000));
        var result = await model.DecideAsync(Input(), CancellationToken.None);
        Assert.Equal(ModelDecision.NoAction, result.Decision);
        Assert.Equal(fallback, result.UsedFallback);
    }

    [Fact]
    public async Task DecideAsync_StopsBeforeRequestWhenTokenBudgetIsInsufficient()
    {
        var handler = new RecordingHandler("""{"choices":[]}""");
        using var client = new HttpClient(handler);
        var model = CreateModel(client, new TokenBudget(10));

        await Assert.ThrowsAsync<TokenBudgetExceededException>(
            () => model.DecideAsync(Input(), CancellationToken.None));

        Assert.Equal(0, handler.RequestCount);
    }

    [Fact]
    public void TokenBudget_PersistsAndSharesUsageAcrossRunnerInstances()
    {
        var path = Path.Combine(Path.GetTempPath(), "agent-budget-" + Guid.NewGuid().ToString("N") + ".txt");
        try
        {
            var firstRunner = new TokenBudget(100, path);
            firstRunner.Reserve(30);
            firstRunner.Reconcile(30, 20);

            var nextRunner = new TokenBudget(100, path);
            Assert.Equal(20, nextRunner.Used);
            nextRunner.Reserve(70);
            Assert.Throws<TokenBudgetExceededException>(() => nextRunner.Reserve(11));
        }
        finally
        {
            foreach (var file in Directory.GetFiles(
                         Path.GetDirectoryName(path)!,
                         Path.GetFileName(path) + "*"))
                File.Delete(file);
        }
    }

    private static OpenAiCompatibleAgentModel CreateModel(HttpClient client, TokenBudget budget) =>
        new(client, new AgentModelOptions
        {
            BaseUri = new Uri("https://unit.test/v1/"),
            ModelId = "test-model",
            ApiKey = "test-key",
            MaxOutputTokens = 80,
            MaxTotalTokens = 10_000
        }, budget);

    private static AgentModelInput Input() => new(
        "agent-a",
        """{"type":"curious"}""",
        """{"goal":"conversation"}""",
        """{"bio":"likes hiking","answers":{"1":[10]}}""",
        "previously discussed hiking",
        null,
        "prompt-v1");

    private sealed class RecordingHandler(string body) : HttpMessageHandler
    {
        public int RequestCount { get; private set; }
        public string? Model { get; private set; }
        public string? Authorization { get; private set; }
        public string? UserMessage { get; private set; }

        protected override async Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            RequestCount++;
            Authorization = request.Headers.Authorization?.Parameter;
            using var payload = System.Text.Json.JsonDocument.Parse(
                await request.Content!.ReadAsStringAsync(cancellationToken));
            Model = payload.RootElement.GetProperty("model").GetString();
            UserMessage = payload.RootElement.GetProperty("messages")[1].GetProperty("content").GetString();
            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(body, Encoding.UTF8, "application/json")
            };
        }
    }

    private sealed class RepairHandler : HttpMessageHandler
    {
        private int _requests;

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var body = ++_requests == 1
                ? """{"choices":[{"message":{"content":""}}],"usage":{"total_tokens":80}}"""
                : """{"choices":[{"message":{"content":[{"type":"text","text":"{\"message_text\":\"Привет!\"}"}]}}],"usage":{"total_tokens":80}}""";
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
                { Content = new StringContent(body, Encoding.UTF8, "application/json") });
        }
    }
}
