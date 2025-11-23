namespace TInterestAPI.DTOs
{
    public class ProfileDto
    {
        public string FirstName { get; set; } = null!;
        public string LastName { get; set; } = null!;
        public string? AvatarUrl { get; set; }
        public string? Phone { get; set; }
        public string? City { get; set; }
        public string? About { get; set; }
        public string Education { get; set; } = "";
        public string Skills { get; set; } = "";
        public decimal DesiredSalary { get; set; }
        public bool IsPublic { get; set; }
    }
}