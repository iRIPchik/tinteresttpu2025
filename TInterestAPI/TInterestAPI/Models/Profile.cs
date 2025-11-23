using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace TInterestAPI.Models
{
    public class Profile
    {
        [Key]
        public int Id { get; set; }

        public string UserId { get; set; } = null!;

        [ForeignKey(nameof(UserId))]
        public ApplicationUser User { get; set; } = null!;

        public string? Phone { get; set; }
        public string? City { get; set; }
        public string? About { get; set; }

        public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
    }
}