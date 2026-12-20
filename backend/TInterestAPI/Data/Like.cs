using System.ComponentModel.DataAnnotations;

namespace TInterestAPI.Data
{
    //
    // Лайк одного пользователя другому. 
    // Используется в механике "лайк → взаимный лайк → матч".
    // 
    public class Like
    {
        //
        // Первичный ключ.
        // 
        [Key]
        public int Id { get; set; }

        //
        // Пользователь, который поставил лайк.
        // 
        [Required]
        public string FromUserId { get; set; } = string.Empty;
        public ApplicationUser FromUser { get; set; } = null!;

        //
        // Пользователь, которому поставили лайк.
        // 
        [Required]
        public string ToUserId { get; set; } = string.Empty;
        public ApplicationUser ToUser { get; set; } = null!;

        //
        // Время, когда лайк был поставлен.
        // 
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

        //
        // True means a dislike (excluded from matching feed).
        //
        public bool IsDislike { get; set; } = false;
    }
}
