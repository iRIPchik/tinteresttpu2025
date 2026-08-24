namespace TInterestAPI.Models;

public class AutoLoginOptions
{
    public Dictionary<string, AutoLoginLinkOptions> Links { get; set; } = new(StringComparer.OrdinalIgnoreCase);
}

public class AutoLoginLinkOptions
{
    public string AccessKey { get; set; } = string.Empty;
    public List<string> Nicknames { get; set; } = new();
}
