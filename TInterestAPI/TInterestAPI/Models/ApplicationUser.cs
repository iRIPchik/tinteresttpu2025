using Microsoft.AspNetCore.Identity;

namespace TInterestAPI.Models
{
    public class ApplicationUser : IdentityUser
    {
        public string? FirstName { get; set; }
        public string? LastName { get; set; }
        public string? AvatarUrl { get; set; }
        public List<UserAnswer> UserAnswers { get; set; } = new();

        public Profile? Profile { get; set; }
        public Questionnaire? Questionnaire { get; set; }
    }
}