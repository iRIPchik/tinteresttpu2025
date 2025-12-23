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

        var title = result.Succeeded ? "Email подтверждён!" : "Ошибка подтверждения";
        var message = result.Succeeded
            ? "Вкладка закроется автоматически через пару секунд."
            : "Не удалось подтвердить email. Попробуйте открыть ссылку ещё раз.";
        var statusClass = result.Succeeded ? "success" : "error";
        var autoCloseScript = result.Succeeded
            ? "setTimeout(() => { window.close(); }, 2500);"
            : string.Empty;

        var html = $$"""
            <!doctype html>
            <html lang="ru">
            <head>
                <meta charset="utf-8" />
                <meta name="viewport" content="width=device-width, initial-scale=1" />
                <title>Подтверждение email</title>
                <style>
                    :root {
                        --ti-accent: #e91e63;
                        --ti-text: #1a1a1a;
                        --ti-muted: #666666;
                        --ti-error: #d32f2f;
                        --ti-bg: #f9f9f9;
                        --ti-border: #e4e4e4;
                    }
                    * { box-sizing: border-box; }
                    body {
                        margin: 0;
                        font-family: Arial, sans-serif;
                        background: #ffffff;
                        color: var(--ti-text);
                    }
                    .page {
                        min-height: 100vh;
                        display: flex;
                        align-items: center;
                        justify-content: center;
                        padding: 24px;
                    }
                    .card {
                        width: min(520px, 100%);
                        background: var(--ti-bg);
                        border: 1px solid var(--ti-border);
                        border-radius: 12px;
                        padding: 28px;
                        text-align: center;
                    }
                    .brand {
                        margin: 0 0 8px;
                        font-size: 12px;
                        font-weight: 700;
                        letter-spacing: 0.3px;
                        text-transform: uppercase;
                        color: var(--ti-accent);
                    }
                    .title {
                        margin: 0 0 12px;
                        font-size: 24px;
                        font-weight: 700;
                        color: var(--ti-accent);
                    }
                    .page.error .title { color: var(--ti-error); }
                    .message {
                        margin: 0;
                        font-size: 16px;
                        color: var(--ti-muted);
                    }
                </style>
            </head>
            <body>
                <div class="page {{statusClass}}">
                    <div class="card">
                        <div class="brand">TInterest</div>
                        <h1 class="title">{{title}}</h1>
                        <p class="message">{{message}}</p>
                    </div>
                </div>
                <script>
                    {{autoCloseScript}}
                </script>
            </body>
            </html>
            """;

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
