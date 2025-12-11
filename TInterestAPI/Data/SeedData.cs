using Microsoft.AspNetCore.Identity;

namespace TInterestAPI.Data;

//
// Инициализация стартовых пользователей и их онбординга.
// Данные добавляются только если пользователя ещё нет.
// 
public static class SeedData
{
    public static async Task InitializeAsync(UserManager<ApplicationUser> userManager, AppDbContext context)
    {
        // -----------------------
        // Стартовые данные (10 пользователей)
        // -----------------------
        var users = new[]
        {
            new { Email = "anya@test.ru",     Name = "Аня",     Nick = "anya",     Bio = "Люблю путешествия, фото и котиков",     City = "Москва",           Answers = new[] { 101,104,105,107 } },
            new { Email = "katya@test.ru",    Name = "Катя",    Nick = "katya",    Bio = "Кино, книги, уютные вечера",           City = "Санкт-Петербург",  Answers = new[] { 102,103,106 } },
            new { Email = "dima@test.ru",     Name = "Дима",    Nick = "dima",     Bio = "Спорт, игры, активный отдых",          City = "Екатеринбург",     Answers = new[] { 101,105,107 } },
            new { Email = "masha@test.ru",    Name = "Маша",    Nick = "masha",    Bio = "Искусство, музыка, глубокие разговоры", City = "Краснодар",        Answers = new[] { 106,107,203 } },
            new { Email = "sasha@test.ru",    Name = "Саша",    Nick = "sasha",    Bio = "Технологии, саморазвитие, наука",      City = "Новосибирск",      Answers = new[] { 102,403 } },
            new { Email = "lena@test.ru",     Name = "Лена",    Nick = "lena",     Bio = "Путешествия, флирт, приключения",      City = "Казань",           Answers = new[] { 104,201 } },
            new { Email = "pavel@test.ru",    Name = "Павел",   Nick = "pavel",    Bio = "Спорт, ЗОЖ, ранний подъём",            City = "Москва",           Answers = new[] { 101,707 } },
            new { Email = "nastya@test.ru",   Name = "Настя",   Nick = "nastya",   Bio = "Творчество, искусство, бохо",          City = "Воронеж",          Answers = new[] { 106,603 } },
            new { Email = "ilya@test.ru",     Name = "Илья",    Nick = "ilya",     Bio = "Кино, музыка, ночная жизнь",           City = "Санкт-Петербург",  Answers = new[] { 102,702 } },
            new { Email = "vika@test.ru",     Name = "Вика",    Nick = "vika",     Bio = "Психология, общение, друзья",          City = "Ростов-на-Дону",   Answers = new[] { 203,204 } }
        };

        // -----------------------
        // Создание пользователей и их онбординг-ответов
        // -----------------------
        foreach (var u in users)
        {
            // Пропускаем, если пользователь уже существует
            if (await userManager.FindByEmailAsync(u.Email) != null)
                continue;

            // Создание пользователя
            var user = new ApplicationUser
            {
                UserName = u.Email,
                Email = u.Email,
                FirstName = u.Name,
                Nickname = u.Nick,
                Bio = u.Bio,
                City = u.City,
                EmailConfirmed = true,
                IsOnboardingCompleted = true,
                RegisteredAt = DateTime.UtcNow.AddDays(-Random.Shared.Next(1, 30))
            };

            await userManager.CreateAsync(user, "Qwerty123!");

            // -----------------------
            // Создание онбординга (7 вопросов)
            // -----------------------
            for (int q = 1; q <= 7; q++)
            {
                // Для первого вопроса добавляются ВСЕ интересы
                // Для остальных — берётся только первый интерес
                var selected = q == 1
                    ? u.Answers.ToList()
                    : new List<int> { u.Answers.First() };

                context.OnboardingAnswers.Add(new OnboardingAnswer
                {
                    UserId = user.Id,
                    QuestionId = q,
                    SelectedOptionIds = selected,
                    AnsweredAt = DateTime.UtcNow
                });
            }
        }

        // -----------------------
        // Сохранение изменений
        // -----------------------
        await context.SaveChangesAsync();
    }
}
