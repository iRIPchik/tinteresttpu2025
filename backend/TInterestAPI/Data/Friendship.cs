// Data/Friendship.cs
using Supabase.Gotrue;
using System.ComponentModel.DataAnnotations;

namespace TInterestAPI.Data;

public class Friendship
{
    [Key]
    public int Id { get; set; }
    [Required]
    public string UserId1 { get; set; } = string.Empty;
    [Required]
    public string UserId2 { get; set; } = string.Empty;

    public DateTime BecameFriendsAt { get; set; } = DateTime.UtcNow;

    [Required]
    public string PairKey { get; set; } = string.Empty;

}