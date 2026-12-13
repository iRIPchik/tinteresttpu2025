using System.Text.Json;
using AgentSandbox.Policies;
using Xunit;

namespace AgentSandbox.Tests;

public sealed class RulePolicyTests
{
    [Fact]
    public void NormalizesQuestionnaireCardsReturnedByMatchingApi()
    {
        using var card = JsonDocument.Parse("""
            [{"questionId":1,"selected":["Books","Walking"]},{"questionId":2,"selected":["Unknown answer"]}]
            """);
        var questions = new Dictionary<int, QuestionnaireQuestion>
        {
            [1] = new(1, 2, [new(102, "Books"), new(101, "Walking")]),
            [2] = new(2, 2, [new(201, "Cinema")])
        };
        var normalized = QuestionnaireAnswers.Normalize(card.RootElement, questions);
        Assert.Equal(new[] { 101, 102 }, normalized.GetProperty("1").Deserialize<int[]>());
        Assert.False(normalized.TryGetProperty("2", out _));
    }

    [Fact]
    public void Decide_IsDeterministicForSameAgentSeedAndInput()
    {
        using var preferences = JsonDocument.Parse("""
            {"selectivity":0.2,"preferredQuestionOptions":{"1":[10],"2":[20]}}
            """);
        using var personality = JsonDocument.Parse("""{"activity":0.9}""");
        using var answers = JsonDocument.Parse("""{"1":[10],"2":[20]}""");

        var first = RulePolicy.Decide("agent-a", 42, personality.RootElement,
            preferences.RootElement, answers.RootElement);
        var replay = RulePolicy.Decide("agent-a", 42, personality.RootElement,
            preferences.RootElement, answers.RootElement);

        Assert.Equal(first, replay);
        Assert.Equal(1, first.Compatibility);
    }

    [Fact]
    public void Decide_DistinguishesPreferenceMatchFromMismatch()
    {
        using var preferences = JsonDocument.Parse("""
            {"selectivity":0.1,"preferredQuestionOptions":{"1":[10],"2":[20]}}
            """);
        using var personality = JsonDocument.Parse("""{"activity":0.8}""");
        using var match = JsonDocument.Parse("""{"1":[10],"2":[20]}""");
        using var mismatch = JsonDocument.Parse("""{"1":[99],"2":[98]}""");

        var positive = Enumerable.Range(0, 100)
            .Select(seed => RulePolicy.Decide("agent-a", seed, personality.RootElement,
                preferences.RootElement, match.RootElement))
            .First(result => result.Decision == AgentDecision.Like);
        var negative = Enumerable.Range(0, 100)
            .Select(seed => RulePolicy.Decide("agent-a", seed, personality.RootElement,
                preferences.RootElement, mismatch.RootElement))
            .First(result => result.Decision == AgentDecision.Dislike);

        Assert.Equal(AgentDecision.Like, positive.Decision);
        Assert.Equal("preference_mismatch", negative.Reason);
    }
}
