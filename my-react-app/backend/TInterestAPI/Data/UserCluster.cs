using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace TInterestAPI.Data;

public class UserCluster
{
    [Required]
    public string UserId { get; set; } = null!;
    public ApplicationUser User { get; set; } = null!;

    [Required]
    public int ClusterId { get; set; }
    public Cluster Cluster { get; set; } = null!;

    // 0..1
    [Required]
    [Column(TypeName = "real")]
    public float Score { get; set; }

    [Required]
    public bool IsPrimary { get; set; }

    [Required]
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
}
