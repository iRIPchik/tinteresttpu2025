using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using System.Text.Json;

namespace TInterestAPI.Data
{
    public class OnboardingAnswer
    {
        // ──────────────────────────────────────────────────────────────
        //   Первичный ключ
        // ──────────────────────────────────────────────────────────────
        [Key]
        public int Id { get; set; }

        // ──────────────────────────────────────────────────────────────
        //   Внешний ключ на пользователя
        // ──────────────────────────────────────────────────────────────
        [Required]
        public string UserId { get; set; } = null!;

        [Required]
        public int QuestionId { get; set; }

        // ──────────────────────────────────────────────────────────────
        //   JSON для хранения выбранных опций
        // ──────────────────────────────────────────────────────────────
        [Required]
        [Column(TypeName = "integer[]")]
        public int[] SelectedOptionIds { get; set; } = Array.Empty<int>();

        // ──────────────────────────────────────────────────────────────
        //   Время ответа
        // ──────────────────────────────────────────────────────────────
        [Required]
        public DateTime AnsweredAt { get; set; } = DateTime.UtcNow;

        // ──────────────────────────────────────────────────────────────
        //   Навигационное свойство
        // ──────────────────────────────────────────────────────────────
        public ApplicationUser User { get; set; } = null!;
    }
}
