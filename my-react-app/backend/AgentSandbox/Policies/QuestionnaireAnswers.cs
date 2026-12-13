using System.Text.Json;

namespace AgentSandbox.Policies;

public sealed record QuestionOption(int Id, string Text);
public sealed record QuestionnaireQuestion(int QuestionId, int TotalSteps, QuestionOption[] Options);

public static class QuestionnaireAnswers
{
    public static JsonElement Normalize(JsonElement answers, IReadOnlyDictionary<int, QuestionnaireQuestion> questions)
    {
        if (answers.ValueKind == JsonValueKind.Object)
            return answers.Clone();
        var result = new SortedDictionary<int, int[]>();
        if (answers.ValueKind == JsonValueKind.Array)
        {
            foreach (var answer in answers.EnumerateArray())
            {
                if (!answer.TryGetProperty("questionId", out var questionId) ||
                    !questionId.TryGetInt32(out var id) || !questions.TryGetValue(id, out var question) ||
                    !answer.TryGetProperty("selected", out var selected) || selected.ValueKind != JsonValueKind.Array)
                    continue;
                var labels = selected.EnumerateArray().Where(item => item.ValueKind == JsonValueKind.String)
                    .Select(item => item.GetString()).ToHashSet(StringComparer.Ordinal);
                var ids = question.Options.Where(option => labels.Contains(option.Text)).Select(option => option.Id)
                    .Distinct().Order().ToArray();
                if (ids.Length > 0)
                    result[id] = ids;
            }
        }
        return JsonSerializer.SerializeToElement(result);
    }
}
