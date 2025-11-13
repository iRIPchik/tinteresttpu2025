namespace TInterestApi.Models
{
    public class Profile
    {
        public int Id { get; set; }
        public int UserId { get; set; }
        public string Department { get; set; } = string.Empty;
        public List<string> Interests { get; set; } = new();
        public string Bio { get; set; } = string.Empty;

        public User User { get; set; } = null!;
    }
}