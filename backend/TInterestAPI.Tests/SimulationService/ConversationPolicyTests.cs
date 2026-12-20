using SimulationService.Contracts;
using Xunit;

namespace TInterestAPI.Tests.SimulationService;

public sealed class ConversationPolicyTests
{
    [Theory]
    [InlineData("Давай встретимся завтра", true)]
    [InlineData("Увидимся в кафе?", true)]
    [InlineData("Не хочу переходить к офлайн-общению", true)]
    [InlineData("Расскажи, как прошёл твой день", false)]
    [InlineData("Мне понравилась твоя история про кино", false)]
    public void Meeting_references_are_detected(string text, bool expected)
    {
        Assert.Equal(expected, ConversationPolicy.ContainsRealMeetingReference(text));
    }
}
