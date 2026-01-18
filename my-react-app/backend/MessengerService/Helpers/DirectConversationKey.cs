namespace MessengerService.Helpers;

public static class DirectConversationKey
{
    public static string Build(string firstUserId, string secondUserId)
    {
        var users = new[] { firstUserId.Trim(), secondUserId.Trim() };
        Array.Sort(users, StringComparer.Ordinal);
        return $"{users[0]}:{users[1]}";
    }
}
