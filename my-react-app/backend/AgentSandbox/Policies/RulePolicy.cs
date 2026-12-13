using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace AgentSandbox.Policies;

public enum AgentDecision
{
    Like,
    Dislike,
    NoAction
}

public sealed record RulePolicyResult(AgentDecision Decision, string Reason, double Compatibility);

public static class RulePolicy
{
    public static RulePolicyResult Decide(
        string agentId,
        int runSeed,
        JsonElement personality,
        JsonElement preferences,
        JsonElement candidateAnswers)
    {
        if (candidateAnswers.ValueKind != JsonValueKind.Object || !candidateAnswers.EnumerateObject().Any())
            return new(AgentDecision.NoAction, "missing_questionnaire", 0);
        var shared = CountPreferredAnswers(preferences, candidateAnswers);
        var preferenceCount = CountPreferenceAnswers(preferences);
        var compatibility = preferenceCount == 0
            ? 0.5
            : Math.Clamp((double)shared / preferenceCount, 0, 1);

        var selectivity = ReadNumber(preferences, "selectivity", 0.5);
        var activity = ReadNumber(personality, "activity", 0.5);
        var likeThreshold = 0.35 + selectivity * 0.3;
        var dislikeThreshold = 0.08 + (1 - activity) * 0.12;
        var sample = DeterministicSample(agentId, runSeed, candidateAnswers);

        if (compatibility >= likeThreshold && sample < 0.35 + activity * 0.35)
            return new(AgentDecision.Like, "preference_match", compatibility);
        if (compatibility <= dislikeThreshold && sample > 0.55)
            return new(AgentDecision.Dislike, "preference_mismatch", compatibility);
        return new(AgentDecision.NoAction, "between_preference_thresholds", compatibility);
    }

    public static bool ShouldView(string agentId, int runSeed, string candidateId, double probability) =>
        Sample($"{agentId}:{runSeed}:{candidateId}:view") < Math.Clamp(probability, 0, 1);

    public static bool SampleDecision(string agentId, int runSeed, JsonElement answers, out double sample)
    {
        sample = DeterministicSample(agentId, runSeed, answers);
        return sample < 1;
    }

    private static int CountPreferredAnswers(JsonElement preferences, JsonElement answers)
    {
        if (preferences.ValueKind != JsonValueKind.Object ||
            !preferences.TryGetProperty("preferredQuestionOptions", out var preferred) ||
            preferred.ValueKind != JsonValueKind.Object ||
            answers.ValueKind != JsonValueKind.Object)
            return 0;

        var shared = 0;
        foreach (var question in preferred.EnumerateObject())
        {
            if (!answers.TryGetProperty(question.Name, out var candidateValues) ||
                candidateValues.ValueKind != JsonValueKind.Array ||
                question.Value.ValueKind != JsonValueKind.Array)
                continue;

            var candidateSet = candidateValues.EnumerateArray()
                .Select(ValueKey)
                .ToHashSet(StringComparer.Ordinal);
            if (question.Value.EnumerateArray().Any(value => candidateSet.Contains(ValueKey(value))))
                shared++;
        }
        return shared;
    }

    private static int CountPreferenceAnswers(JsonElement preferences) =>
        preferences.ValueKind == JsonValueKind.Object &&
        preferences.TryGetProperty("preferredQuestionOptions", out var preferred) &&
        preferred.ValueKind == JsonValueKind.Object
            ? preferred.EnumerateObject().Count()
            : 0;

    private static string ValueKey(JsonElement value) =>
        value.ValueKind == JsonValueKind.String ? value.GetString() ?? "" : value.GetRawText();

    private static double ReadNumber(JsonElement element, string name, double fallback) =>
        element.ValueKind == JsonValueKind.Object &&
        element.TryGetProperty(name, out var value) &&
        value.TryGetDouble(out var number)
            ? Math.Clamp(number, 0, 1)
            : fallback;

    private static double DeterministicSample(string agentId, int seed, JsonElement answers)
    {
        var input = $"{agentId}:{seed}:{answers.GetRawText()}";
        return Sample(input);
    }

    private static double Sample(string input)
    {
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes(input));
        var value = BitConverter.ToUInt64(hash, 0);
        return value / (double)ulong.MaxValue;
    }
}
