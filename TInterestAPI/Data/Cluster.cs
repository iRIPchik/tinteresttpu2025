using System.ComponentModel.DataAnnotations;

namespace TInterestAPI.Data;

public class Cluster
{
    [Key]
    public int Id { get; set; }          // 1..48

    [Required]
    public string Code { get; set; } = null!;   // "D01", "C04"...

    [Required]
    public string Name { get; set; } = null!;   // "Активный outdoor"

    [Required]
    public string Family { get; set; } = null!; // "Leisure"/"Values"/...
}
