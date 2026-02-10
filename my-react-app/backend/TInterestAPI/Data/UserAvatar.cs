using System.ComponentModel.DataAnnotations;

namespace TInterestAPI.Data;

public class UserAvatar
{
    [Key]
    public int Id { get; set; }

    [Required]
    public string UserId { get; set; } = null!;

    [Required]
    public string Url { get; set; } = null!; // "/avatars/{userId}/{fileName}"

    public bool IsPrimary { get; set; } = false;

    public double FocalPointX { get; set; } = 0.5d;

    public double FocalPointY { get; set; } = 0.22d;

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public ApplicationUser User { get; set; } = null!;
}
