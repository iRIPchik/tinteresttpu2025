using System.Text.RegularExpressions;

namespace SimulationService.Contracts;

/// <summary>
/// Keeps simulated conversations online-only. The policy is a backstop for
/// model prompts, so a malformed or over-eager model cannot send a real-world
/// meeting proposal to the site.
/// </summary>
public static class ConversationPolicy
{
    private static readonly Regex RealMeetingPattern = new(
        @"\bвстреч\w*\b|\bувидимся\b|\bпогуля\w*\b|\bпойд[её]м\b|\bзаходи\b|\bприходи\b|\bофлайн\b|\bвживую\b|\bin\s+person\b|\bmeet(?:ing)?\b|\bdate\b|давай\s+(встретимся|погуляем|сходим)|(на|в)\s+(кофе|кафе|бар|ресторан|парк)",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    public static bool ContainsRealMeetingReference(string? text) =>
        !string.IsNullOrWhiteSpace(text) && RealMeetingPattern.IsMatch(text);
}
