namespace TInterestAPI.Models
{
    public class QuestionOption
    {
        public int Id { get; set; }
        public string Text { get; set; } = null!;          

        public int QuestionId { get; set; }
        public Question Question { get; set; } = null!;
    }
}