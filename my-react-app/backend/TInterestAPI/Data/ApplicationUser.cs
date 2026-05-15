using Microsoft.AspNetCore.Identity;
using TInterestAPI.Models;
using TInterestAPI.Services;
using TInterestAPI.Data; // ← добавь эту строку


namespace TInterestAPI.Data;

//
// Расширенная модель пользователя Identity.
// Добавляет профильные данные, необходимые для приложения.
// 
public class ApplicationUser : IdentityUser
{

    // ──────────────────────────────────────────────────────────────
    //   Основные данные профиля
    // ──────────────────────────────────────────────────────────────


    //Имя пользователя.
    public string FirstName { get; set; } = string.Empty;

    //Фамилия пользователя.
    public string LastName { get; set; } = string.Empty;

    //
    // Уникальный никнейм.
    // Индекс уникальности создаётся в AppDbContext.
    // 
    public string Nickname { get; set; } = string.Empty;

    //
    // Краткая биография.
    // Может быть пустой.
    // 
    public string? Bio { get; set; } = string.Empty;

    public DateOnly? BirthDate { get; set; }
    public string? JobTitle { get; set; } = string.Empty;
    //
    // Название города.
    // Подгружается из JSON списка.
    // 
    public string? City { get; set; } = string.Empty;

    //
    // Путь к аватарке пользователя.
    // Хранится в wwwroot/avatars.
    // 
    public string? AvatarUrl { get; set; }



    // ──────────────────────────────────────────────────────────────
    //   Онбординг / анкетирование
    // ──────────────────────────────────────────────────────────────


    //
    // Флаг завершения онбординга.
    // Пока false — пользователь не участвует в поиске / матчах.
    // 
    public bool IsOnboardingCompleted { get; set; } = false;

    //
    // Ответы пользователя на вопросы анкеты.
    // Один-ко-многим.
    // 
    public ICollection<OnboardingAnswer> OnboardingAnswers { get; set; }
        = new List<OnboardingAnswer>();



    // ──────────────────────────────────────────────────────────────
    //   Служебные поля
    // ──────────────────────────────────────────────────────────────


    //
    // Дата регистрации пользователя (UTC).
    // Заполняется автоматически.
    // 
    public DateTime RegisteredAt { get; set; } = DateTime.UtcNow;

    //
    // Время последней активности пользователя (UTC).
    // 
    public DateTime LastSeenAt { get; set; } = DateTime.UtcNow;
}
