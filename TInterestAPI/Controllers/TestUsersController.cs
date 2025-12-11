// Controllers/TestUsersController.cs
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using TInterestAPI.Data;

namespace TInterestAPI.Controllers;

[Route("api/[controller]")]
[ApiController]
public class TestUsersController : ControllerBase
{
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly AppDbContext _context;

    public TestUsersController(UserManager<ApplicationUser> userManager, AppDbContext context)
    {
        _userManager = userManager;
        _context = context;
    }

    // POST api/testusers/create
    [HttpPost("create")]
    public async Task<IActionResult> CreateTestUser([FromBody] TestUserCreateDto dto)
    {
        var existingByEmail = await _userManager.FindByEmailAsync(dto.Email);
        if (existingByEmail != null)
            return BadRequest($"Пользователь с email {dto.Email} уже существует");

        var existingByNickname = await _userManager.Users
            .AnyAsync(u => u.Nickname == dto.Nickname);
        if (existingByNickname)
            return BadRequest($"Никнейм {dto.Nickname} уже занят");

        var user = new ApplicationUser
        {
            UserName = dto.Email,
            Email = dto.Email,
            FirstName = dto.FirstName,
            LastName = dto.LastName,
            Nickname = dto.Nickname,
            Bio = dto.Bio ?? "",
            City = dto.City,
            JobTitle = dto.JobTitle,
            BirthDate = dto.BirthDate ?? new DateOnly(1995, 1, 1),
            EmailConfirmed = true,
            IsOnboardingCompleted = true,
            RegisteredAt = DateTime.UtcNow
        };

        var result = await _userManager.CreateAsync(user, dto.Password);
        if (!result.Succeeded)
            return BadRequest(result.Errors);

        // Заполняем анкету, если указаны ответы
        if (dto.Answers != null && dto.Answers.Any())
        {
            foreach (var kvp in dto.Answers)
            {
                _context.OnboardingAnswers.Add(new OnboardingAnswer
                {
                    UserId = user.Id,
                    QuestionId = kvp.Key,
                    SelectedOptionIds = kvp.Value
                });
            }
            await _context.SaveChangesAsync();
        }

        return Ok(new
        {
            message = "Тестовый пользователь создан",
            userId = user.Id,
            email = user.Email
        });
    }
}

// DTO для создания тестового пользователя
public class TestUserCreateDto
{
    public string Email { get; set; } = "test1@test.ru";
    public string Password { get; set; } = "Qwerty123!";
    public string FirstName { get; set; } = "Тест";
    public string LastName { get; set; } = "Тестов";
    public string Nickname { get; set; } = "testuser1";
    public string? Bio { get; set; }
    public string? City { get; set; }
    public string? JobTitle { get; set; }          // ← новое
    public DateOnly? BirthDate { get; set; }       // ← новое
    public Dictionary<int, List<int>>? Answers { get; set; } // например { 1: [101,104], 5: [501] }
}