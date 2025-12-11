// Data/Friendship.cs
using System.ComponentModel.DataAnnotations;

namespace TInterestAPI.Data;

public class Friendship
{
    [Key]
    public int Id { get; set; }

    public string UserId1 { get; set; } = string.Empty;
    public string UserId2 { get; set; } = string.Empty;

    public DateTime BecameFriendsAt { get; set; } = DateTime.UtcNow;

    // Для уникальности пары (A-B и B-A — одно и то же)
    public string SortedKey => UserId1.CompareTo(UserId2) < 0
        ? $"{UserId1}_{UserId2}"
        : $"{UserId2}_{UserId1}";
}