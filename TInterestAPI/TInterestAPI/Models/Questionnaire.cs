using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace TInterestAPI.Models
{
    public class Questionnaire
    {
        [Key]
        public int Id { get; set; }

        public string UserId { get; set; } = null!;

        [ForeignKey(nameof(UserId))]
        public ApplicationUser User { get; set; } = null!;

        public string? Education { get; set; }
        public string? Skills { get; set; }
        public decimal DesiredSalary { get; set; } = 0;
        public bool IsPublic { get; set; } = false;
    }
}