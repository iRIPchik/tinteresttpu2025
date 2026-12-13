namespace TInterestAPI.Services;

public static class OnboardingAnswerValidator
{
    public static bool TryNormalizeAnswersByQuestionId(
        IReadOnlyDictionary<int, int[]>? payload,
        out Dictionary<int, int[]> normalized,
        out string error)
    {
        normalized = new Dictionary<int, int[]>();
        error = string.Empty;

        if (payload is null)
        {
            error = "Пустые данные";
            return false;
        }

        var validOptionsByQuestionId = OnboardingData.Questions
            .ToDictionary(
                question => question.Id,
                question => question.Options.Select(option => option.Id).ToHashSet());

        foreach (var (questionId, selectedIds) in payload)
        {
            if (!validOptionsByQuestionId.TryGetValue(questionId, out var validOptionIds))
            {
                error = $"Неверный QuestionId: {questionId}";
                return false;
            }

            var ids = (selectedIds ?? Array.Empty<int>())
                .Distinct()
                .ToArray();

            var invalidIds = ids
                .Where(optionId => !validOptionIds.Contains(optionId))
                .ToArray();

            if (invalidIds.Length > 0)
            {
                error =
                    $"Вопрос {questionId}: варианты {string.Join(", ", invalidIds)} не принадлежат этому вопросу";
                return false;
            }

            normalized[questionId] = ids;
        }

        return true;
    }

    public static bool TryNormalizeAnswersByIndex(
        IReadOnlyDictionary<int, int[]>? payload,
        out Dictionary<int, int[]> normalized,
        out string error)
    {
        normalized = new Dictionary<int, int[]>();
        error = string.Empty;

        if (payload is null || payload.Count == 0)
        {
            error = "Пустые данные";
            return false;
        }

        foreach (var index in payload.Keys)
        {
            if (index < 1 || index > OnboardingData.Questions.Count)
            {
                error = $"Неверный индекс вопроса: {index}";
                return false;
            }
        }

        for (var index = 1; index <= OnboardingData.Questions.Count; index++)
        {
            if (!payload.TryGetValue(index, out var selectedIds))
            {
                error = $"Вопрос {index}: требуется ответ";
                return false;
            }

            var question = OnboardingData.Questions[index - 1];
            var validOptionIds = question.Options
                .Select(option => option.Id)
                .ToHashSet();

            var ids = (selectedIds ?? Array.Empty<int>())
                .Distinct()
                .ToArray();

            if (ids.Length == 0)
            {
                error = $"Вопрос {index}: выберите минимум один вариант";
                return false;
            }

            var invalidIds = ids
                .Where(id => !validOptionIds.Contains(id))
                .ToArray();

            if (invalidIds.Length > 0)
            {
                error =
                    $"Вопрос {index}: варианты {string.Join(", ", invalidIds)} не принадлежат этому вопросу";
                return false;
            }

            normalized[index] = ids;
        }

        return true;
    }
}
