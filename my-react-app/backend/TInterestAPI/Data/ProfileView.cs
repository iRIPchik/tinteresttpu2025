// Data/ProfileView.cs
namespace TInterestAPI.Data;

public class ProfileView
{
    public int Id { get; set; }
    public string ViewerId { get; set; } = string.Empty;
    public string ViewedId { get; set; } = string.Empty;
    public DateTime ViewedAt { get; set; } = DateTime.UtcNow;
}