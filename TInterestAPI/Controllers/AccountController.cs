using MailKit.Net.Smtp;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using System.IdentityModel.Tokens.Jwt;
using System.Net.Mail;
using System.Security.Claims;
using System.Text;
using TInterestAPI.Data;
using TInterestAPI.Models;
using TInterestAPI.Services;

namespace TInterestAPI.Controllers;

//
// Контроллер для работы с аккаунтами: регистрация, логин, подтверждение email.
// 
[Route("api/[controller]")]
[ApiController]
public class AccountController : ControllerBase
{
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly ICustomEmailSender _emailSender;
    private readonly IConfiguration _config;

    public AccountController(
        UserManager<ApplicationUser> userManager,
        ICustomEmailSender emailSender,
        IConfiguration config)
    {
        _userManager = userManager;
        _emailSender = emailSender;
        _config = config;
    }

    //
    // Регистрация нового пользователя.
    // 
    [HttpPost("register")]
    public async Task<IActionResult> Register([FromBody] RegisterDto model)
    {
        // Валидация email
        if (string.IsNullOrWhiteSpace(model.Email) || !model.Email.Contains("@"))
            return BadRequest("Некорректный email");

        // Проверка: email уже занят
        if (await _userManager.FindByEmailAsync(model.Email) != null)
            return BadRequest("Этот email уже зарегистрирован.");

        var nickname = model.Nickname?.Trim();

if (string.IsNullOrWhiteSpace(nickname))
    return BadRequest("Никнейм обязателен");

// Проверка: никнейм должен начинаться с '@'
if (!nickname.StartsWith("@"))
    return BadRequest("Никнейм должен начинаться с символа @");

// Проверка: после '@' должен быть текст
if (nickname.Length < 2)
    return BadRequest("Никнейм должен содержать символы после @");

        if (await _userManager.Users.AnyAsync(u => u.Nickname == nickname))
            return BadRequest("Этот никнейм уже занят. Выберите другой.");


        if (model.Password != model.ConfirmPassword)
            return BadRequest("Пароли не совпадают");

        var user = new ApplicationUser
        {
            UserName = model.Email,
            Email = model.Email,
            FirstName = model.FirstName.Trim(),
            LastName = model.LastName.Trim(),
            Nickname = model.Nickname.Trim(),
            RegisteredAt = DateTime.UtcNow
        };

        var result = await _userManager.CreateAsync(user, model.Password);
        if (!result.Succeeded)
            return BadRequest(result.Errors.Select(e => e.Description));

        // Генерация токена подтверждения email
        var token = await _userManager.GenerateEmailConfirmationTokenAsync(user);
        var encoded = WebEncoders.Base64UrlEncode(Encoding.UTF8.GetBytes(token));
        var callbackUrl = Url.Link("ConfirmEmailRoute", new { userId = user.Id, token = encoded });

        // Отправка письма с подтверждением
        try
        {
            await _emailSender.SendConfirmationAsync(model.Email, callbackUrl);
        }
        catch (Exception ex) when (
            ex is SmtpFailedRecipientException ||
            ex is SmtpCommandException ||
            ex.Message.Contains("does not exist", StringComparison.OrdinalIgnoreCase) ||
            ex.Message.Contains("Mailbox unavailable", StringComparison.OrdinalIgnoreCase))
        {
            await _userManager.DeleteAsync(user);
            return BadRequest("Указанный email не существует или недоступен. Проверьте правильность адреса.");
        }
        catch (SmtpException)
        {
            await _userManager.DeleteAsync(user);
            return BadRequest("Не удалось отправить письмо на этот адрес. Попробуйте другой email.");
        }
        catch (Exception)
        {
            await _userManager.DeleteAsync(user);
            return StatusCode(500, "Внутренняя ошибка сервера. Попробуйте позже.");
        }

        return Ok(new { message = "Регистрация успешна! Проверьте почту и подтвердите email." });
    }

    //
    // Авторизация пользователя.
    // 
    [HttpPost("login")]
    public async Task<IActionResult> Login([FromBody] LoginDto model)
    {
        var user = await _userManager.FindByEmailAsync(model.Email);
        if (user == null || !await _userManager.CheckPasswordAsync(user, model.Password))
            return Unauthorized("Неверный email или пароль");

        if (!user.EmailConfirmed)
            return BadRequest("Email не подтверждён");

        var token = GenerateJwtToken(user);
        return Ok(new AuthResponseDto
        {
            Token = token,
            UserId = user.Id,
            Email = user.Email!,
            Nickname = user.Nickname
        });
    }

    //
    // Подтверждение email по ссылке из письма.
    // 
    [HttpGet("confirm-email", Name = "ConfirmEmailRoute")]
    public async Task<IActionResult> ConfirmEmail(string userId, string token)
    {
        if (string.IsNullOrEmpty(userId) || string.IsNullOrEmpty(token))
            return BadRequest("Неверная ссылка");

        var user = await _userManager.FindByIdAsync(userId);
        if (user == null) return NotFound();

        var decoded = Encoding.UTF8.GetString(WebEncoders.Base64UrlDecode(token));
        var result = await _userManager.ConfirmEmailAsync(user, decoded);

        var html = result.Succeeded
            ? "<h1 style='color:green;text-align:center;margin-top:100px;font-family:Arial,sans-serif;'>Email подтверждён!<br>Можешь закрыть эту вкладку и войти в приложение.</h1>"
            : "<h1 style='color:red;text-align:center;margin-top:100px;'>Ошибка подтверждения</h1>";

        return Content(html, "text/html", Encoding.UTF8);
    }

    //
    // Генерация JWT токена для авторизованного пользователя.
    // 
    private string GenerateJwtToken(ApplicationUser user)
    {
        var claims = new[]
        {
            new Claim(JwtRegisteredClaimNames.Sub, user.Id),
            new Claim(JwtRegisteredClaimNames.Email, user.Email!),
            new Claim(JwtRegisteredClaimNames.UniqueName, user.Nickname),
            new Claim(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString())
        };

        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(_config["Jwt:Key"]!));
        var creds = new SigningCredentials(key, SecurityAlgorithms.HmacSha256);

        var token = new JwtSecurityToken(
            issuer: _config["Jwt:Issuer"],
            audience: _config["Jwt:Audience"],
            claims: claims,
            expires: DateTime.Now.AddDays(30),
            signingCredentials: creds);

        return new JwtSecurityTokenHandler().WriteToken(token);
    }
}
