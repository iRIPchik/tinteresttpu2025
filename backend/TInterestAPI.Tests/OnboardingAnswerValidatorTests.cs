using TInterestAPI.Services;
using Xunit;

namespace TInterestAPI.Tests;

public class OnboardingAnswerValidatorTests
{
    [Fact]
    public void TryNormalizeAnswersByIndex_RejectsOptionThatBelongsToAnotherQuestion()
    {
        var payload = CreateValidPayload();
        payload[1] = [201];

        var isValid = OnboardingAnswerValidator.TryNormalizeAnswersByIndex(
            payload,
            out _,
            out var error);

        Assert.False(isValid);
        Assert.Contains("Вопрос 1", error);
    }

    [Fact]
    public void TryNormalizeAnswersByIndex_DeduplicatesValidSelections()
    {
        var payload = CreateValidPayload();
        payload[1] = [101, 101, 102];

        var isValid = OnboardingAnswerValidator.TryNormalizeAnswersByIndex(
            payload,
            out var normalized,
            out var error);

        Assert.True(isValid, error);
        Assert.Equal([101, 102], normalized[1]);
    }

    [Fact]
    public void TryNormalizeAnswersByIndex_RejectsMissingQuestion()
    {
        var payload = CreateValidPayload();
        payload.Remove(OnboardingData.Questions.Count);

        var isValid = OnboardingAnswerValidator.TryNormalizeAnswersByIndex(
            payload,
            out _,
            out var error);

        Assert.False(isValid);
        Assert.Contains($"Вопрос {OnboardingData.Questions.Count}", error);
    }

    [Fact]
    public void TryNormalizeAnswersByQuestionId_AcceptsPartialAnswersAndRemovesDuplicates()
    {
        var question = OnboardingData.Questions[0];
        var optionId = question.Options[0].Id;
        var payload = new Dictionary<int, int[]>
        {
            [question.Id] = [optionId, optionId]
        };

        var isValid = OnboardingAnswerValidator.TryNormalizeAnswersByQuestionId(
            payload,
            out var normalized,
            out var error);

        Assert.True(isValid, error);
        Assert.Equal([optionId], normalized[question.Id]);
    }

    [Fact]
    public void TryNormalizeAnswersByQuestionId_RejectsOptionFromDifferentQuestion()
    {
        var firstQuestion = OnboardingData.Questions[0];
        var secondQuestion = OnboardingData.Questions[1];
        var payload = new Dictionary<int, int[]>
        {
            [firstQuestion.Id] = [secondQuestion.Options[0].Id]
        };

        var isValid = OnboardingAnswerValidator.TryNormalizeAnswersByQuestionId(
            payload,
            out _,
            out var error);

        Assert.False(isValid);
        Assert.Contains("не принадлежат", error);
    }

    [Fact]
    public void TryNormalizeAnswersByQuestionId_RejectsUnknownQuestion()
    {
        var isValid = OnboardingAnswerValidator.TryNormalizeAnswersByQuestionId(
            new Dictionary<int, int[]> { [999] = [1] },
            out _,
            out var error);

        Assert.False(isValid);
        Assert.Contains("Неверный QuestionId", error);
    }

    private static Dictionary<int, int[]> CreateValidPayload()
        => OnboardingData.Questions
            .Select((question, index) => new
            {
                Index = index + 1,
                OptionId = question.Options.First().Id
            })
            .ToDictionary(x => x.Index, x => new[] { x.OptionId });
}
