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
        public string SelectedOptionIdsJson { get; set; } = "[]";

        [NotMapped]
        public List<int> SelectedOptionIds
        {
            get => JsonSerializer.Deserialize<List<int>>(SelectedOptionIdsJson) ?? new List<int>();
            set => SelectedOptionIdsJson = JsonSerializer.Serialize(value);
        }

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
