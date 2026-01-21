using System.ComponentModel.DataAnnotations;

namespace TInterestAPI.Data;

public class UserBlock
{
    [Key]
    public int Id { get; set; }

    [Required]
    public string BlockerId { get; set; } = string.Empty;
    public ApplicationUser Blocker { get; set; } = null!;

    [Required]
    public string BlockedId { get; set; } = string.Empty;
    public ApplicationUser Blocked { get; set; } = null!;

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
