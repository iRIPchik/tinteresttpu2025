namespace TInterestAPI.Models
{
    public class Question
    {
        public int Id { get; set; }
        public string Text { get; set; } = null!;          
        public string Type { get; set; } = "radio";       

        public List<QuestionOption> Options { get; set; } = new();
        public List<UserAnswer> UserAnswers { get; set; } = new();
    }
}