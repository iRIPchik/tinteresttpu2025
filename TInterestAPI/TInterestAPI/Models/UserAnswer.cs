namespace TInterestAPI.Models
{
    public class UserAnswer
    {
        public int Id { get; set; }

        public string UserId { get; set; } = null!;
        public ApplicationUser User { get; set; } = null!;

        public int QuestionId { get; set; }
        public Question Question { get; set; } = null!;

        public int? SelectedOptionId { get; set; }        
        public QuestionOption? SelectedOption { get; set; }

        public string? TextAnswer { get; set; }          
    }
}