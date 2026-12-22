using MailKit.Net.Smtp;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Options;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using Microsoft.AspNetCore.RateLimiting;
using System.Globalization;
using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Mail;
using System.Security.Claims;
using System.Text;
using System.Text.RegularExpressions;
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
    private readonly IDistributedCache _cache;
    private readonly IOptions<AutoLoginOptions> _autoLoginOptions;
    private readonly ILogger<AccountController> _logger;

    public AccountController(
        UserManager<ApplicationUser> userManager,
        ICustomEmailSender emailSender,
        IConfiguration config,
        IDistributedCache cache,
        IOptions<AutoLoginOptions> autoLoginOptions,
        ILogger<AccountController> logger)
    {
        _userManager = userManager;
        _emailSender = emailSender;
        _config = config;
        _cache = cache;
        _autoLoginOptions = autoLoginOptions;
        _logger = logger;
    }

    private IReadOnlyList<string> ToUserFriendlyErrors(IEnumerable<IdentityError> errors)
    {
        // Keep response contract: array of strings (frontend already consumes this).
        // Translate common Identity codes to clear Russian messages.
        var minLen = _userManager.Options.Password.RequiredLength;
        var uniqueChars = _userManager.Options.Password.RequiredUniqueChars;

        static string Fallback(IdentityError e) =>
            string.IsNullOrWhiteSpace(e.Description) ? "Ошибка валидации." : e.Description;

        var list = new List<string>();
        foreach (var e in errors ?? Enumerable.Empty<IdentityError>())
        {
            var msg = e.Code switch
            {
                nameof(IdentityErrorDescriber.DuplicateEmail) => "Этот email уже зарегистрирован.",
                nameof(IdentityErrorDescriber.InvalidEmail) => "Некорректный email.",
                nameof(IdentityErrorDescriber.DuplicateUserName) => "Пользователь с таким логином уже существует.",
                nameof(IdentityErrorDescriber.InvalidUserName) => "Некорректное имя пользователя.",

                nameof(IdentityErrorDescriber.PasswordTooShort) => $"Пароль должен быть не короче {minLen} символов.",
                nameof(IdentityErrorDescriber.PasswordRequiresDigit) => "Пароль должен содержать хотя бы одну цифру (0-9).",
                nameof(IdentityErrorDescriber.PasswordRequiresUpper) => "Пароль должен содержать хотя бы одну заглавную букву (A-Z).",
                nameof(IdentityErrorDescriber.PasswordRequiresLower) => "Пароль должен содержать хотя бы одну строчную букву (a-z).",
                nameof(IdentityErrorDescriber.PasswordRequiresNonAlphanumeric) => "Пароль должен содержать хотя бы один специальный символ (например, !@#$%).",
                nameof(IdentityErrorDescriber.PasswordRequiresUniqueChars) => $"Пароль должен содержать минимум {uniqueChars} уникальных символов.",

                nameof(IdentityErrorDescriber.PasswordMismatch) => "Неверный пароль.",
                nameof(IdentityErrorDescriber.InvalidToken) => "Неверный или просроченный токен.",

                _ => Fallback(e)
            };

            if (!string.IsNullOrWhiteSpace(msg))
                list.Add(msg);
        }

        // De-duplicate while preserving order.
        return list.Distinct(StringComparer.Ordinal).ToArray();
    }

    //
    // Регистрация нового пользователя.
    // 
    [HttpPost("register")]
    [EnableRateLimiting(RateLimitingConfiguration.AuthenticationPolicy)]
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

        nickname = $"@{nickname.TrimStart('@')}";

        if (nickname.Length < 2)
            return BadRequest("Никнейм должен содержать символы после @");

        if (!Regex.IsMatch(nickname, "^@[A-Za-z0-9_.-]+$"))
            return BadRequest("Никнейм может содержать только латиницу, цифры и символы _.-");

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
            Nickname = nickname,
            RegisteredAt = DateTime.UtcNow,
            EmailConfirmed = true // Автоматически подтверждаем почту
        };

        var result = await _userManager.CreateAsync(user, model.Password);
        if (!result.Succeeded)
            return BadRequest(ToUserFriendlyErrors(result.Errors));

        // Отключили отправку письма подтверждения по просьбе пользователя
        /*
        var token = await _userManager.GenerateEmailConfirmationTokenAsync(user);
        var encoded = WebEncoders.Base64UrlEncode(Encoding.UTF8.GetBytes(token));
        var baseUrl = ResolvePublicBaseUrl();
        var callbackUrl = $"{baseUrl}/api/account/confirm-email?userId={Uri.EscapeDataString(user.Id)}&token={Uri.EscapeDataString(encoded)}";

        try
        {
            await _emailSender.SendConfirmationAsync(user.Email!, callbackUrl);
        }
        catch (Exception)
        {
            // If email fails, user is registered but won't be able to log in without confirmation
        }
        */

        return Ok(new { message = "Регистрация успешна!" });
    }

    //
    // Авторизация пользователя.
    // 
    [HttpPost("login")]
    [EnableRateLimiting(RateLimitingConfiguration.AuthenticationPolicy)]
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
            Nickname = user.Nickname,
            AvatarUrl = user.AvatarUrl,
            IsOnboardingCompleted = user.IsOnboardingCompleted
        });
    }

    //
    // Подтверждение email по ссылке из письма.
    // 
    [HttpGet("auto-login/{linkId}")]
    [EnableRateLimiting(RateLimitingConfiguration.AuthenticationPolicy)]
    public async Task<IActionResult> AutoLogin(string linkId, [FromQuery] string key)
    {
        if (string.IsNullOrWhiteSpace(linkId) || string.IsNullOrWhiteSpace(key))
            return BadRequest("Некорректная ссылка автовхода.");

        var links = _autoLoginOptions.Value.Links;
        if (!links.TryGetValue(linkId, out var linkOptions))
            return NotFound("Ссылка автовхода не найдена.");

        if (string.IsNullOrWhiteSpace(linkOptions.AccessKey) ||
            !string.Equals(linkOptions.AccessKey, key, StringComparison.Ordinal))
        {
            return Unauthorized("Неверный ключ автовхода.");
        }

        var configuredNicknames = linkOptions.Nicknames
            .Select(NormalizeNickname)
            .Where(static nickname => !string.IsNullOrWhiteSpace(nickname))
            .Distinct(StringComparer.Ordinal)
            .ToList();

        if (configuredNicknames.Count == 0)
            return BadRequest("Для этой ссылки не настроены аккаунты автовхода.");

        var availableUsers = await _userManager.Users
            .Where(u => configuredNicknames.Contains(u.Nickname) && u.EmailConfirmed)
            .ToListAsync();

        var usersByNickname = availableUsers
            .GroupBy(u => u.Nickname, StringComparer.Ordinal)
            .ToDictionary(group => group.Key, group => group.First(), StringComparer.Ordinal);

        var orderedAvailableUsers = configuredNicknames
            .Where(usersByNickname.ContainsKey)
            .Select(nickname => usersByNickname[nickname])
            .ToList();

        if (orderedAvailableUsers.Count == 0)
            return NotFound("Нет доступных аккаунтов для автовхода.");

        var counterCacheKey = $"auto-login:counter:{linkId}";
        var currentCounter = await GetNextAutoLoginCounterAsync(counterCacheKey);
        var selectedUser = orderedAvailableUsers[currentCounter % orderedAvailableUsers.Count];

        _logger.LogInformation(
            "Auto-login link {LinkId} selected nickname {Nickname} at counter {Counter}",
            linkId,
            selectedUser.Nickname,
            currentCounter);

        // Auto-login is the controlled demonstration entry point. The claim is
        // signed by the server and lets MessengerService distinguish a message
        // typed by the commission from a message sent by the simulation agent
        // using the same account. It is intentionally absent from normal login.
        var token = GenerateJwtToken(selectedUser, "operator_demo");
        return Ok(new AuthResponseDto
        {
            Token = token,
            UserId = selectedUser.Id,
            Email = selectedUser.Email ?? string.Empty,
            Nickname = selectedUser.Nickname,
            AvatarUrl = selectedUser.AvatarUrl,
            IsOnboardingCompleted = selectedUser.IsOnboardingCompleted
        });
    }

    [HttpGet("confirm-email", Name = "ConfirmEmailRoute")]
    [EnableRateLimiting(RateLimitingConfiguration.AuthenticationPolicy)]
    public async Task<IActionResult> ConfirmEmail(string userId, string token)
    {
        if (string.IsNullOrEmpty(userId) || string.IsNullOrEmpty(token))
            return BadRequest("Неверная ссылка");

        var user = await _userManager.FindByIdAsync(userId);
        if (user == null) return NotFound();

        string decoded;
        try
        {
            decoded = Encoding.UTF8.GetString(WebEncoders.Base64UrlDecode(token));
        }
        catch
        {
            try
            {
                var normalized = token.Replace(' ', '+');
                decoded = Encoding.UTF8.GetString(Convert.FromBase64String(normalized));
            }
            catch
            {
                return BadRequest("Неверный токен");
            }
        }
        var result = await _userManager.ConfirmEmailAsync(user, decoded);

        var title = result.Succeeded ? "Email подтверждён!" : "Ошибка подтверждения";
        var message = result.Succeeded
            ? "Вкладка закроется автоматически через пару секунд."
            : "Не удалось подтвердить email. Попробуйте открыть ссылку ещё раз.";

        return RenderStatusPage(title, message, result.Succeeded, autoClose: result.Succeeded);
    }

    //
    // Запрос на сброс пароля (отправка письма).
    // 
    [HttpPost("request-password-reset")]
    [EnableRateLimiting(RateLimitingConfiguration.AuthenticationPolicy)]
    public async Task<IActionResult> RequestPasswordReset([FromBody] PasswordResetRequestDto model)
    {
        if (string.IsNullOrWhiteSpace(model.Email) || !model.Email.Contains("@"))
            return BadRequest("Некорректный email");

        var user = await _userManager.FindByEmailAsync(model.Email);
        if (user == null || !user.EmailConfirmed)
        {
            return Ok(new { message = "Если аккаунт существует, на почту придет ссылка для сброса пароля." });
        }

        var token = await _userManager.GeneratePasswordResetTokenAsync(user);
        var encoded = WebEncoders.Base64UrlEncode(Encoding.UTF8.GetBytes(token));

        var baseUrl = ResolvePublicBaseUrl();
        var callbackUrl = $"{baseUrl}/api/account/reset-password?userId={Uri.EscapeDataString(user.Id)}&token={Uri.EscapeDataString(encoded)}";

        try
        {
            await _emailSender.SendPasswordResetAsync(user.Email!, callbackUrl);
        }
        catch (Exception ex) when (
            ex is SmtpFailedRecipientException ||
            ex is SmtpCommandException ||
            ex.Message.Contains("does not exist", StringComparison.OrdinalIgnoreCase) ||
            ex.Message.Contains("Mailbox unavailable", StringComparison.OrdinalIgnoreCase))
        {
            return BadRequest("Указанный email не существует или недоступен. Проверьте правильность адреса.");
        }
        catch (SmtpException)
        {
            return BadRequest("Не удалось отправить письмо на этот адрес. Попробуйте другой email.");
        }
        catch (Exception)
        {
            return StatusCode(500, "Внутренняя ошибка сервера. Попробуйте позже.");
        }

        return Ok(new { message = "Если аккаунт существует, на почту придет ссылка для сброса пароля." });
    }

    //
    // Страница сброса пароля по ссылке из письма.
    // 
    [HttpGet("reset-password", Name = "ResetPasswordPageRoute")]
    public IActionResult ResetPasswordPage(string userId, string token)
    {
        if (string.IsNullOrEmpty(userId) || string.IsNullOrEmpty(token))
            return BadRequest("Неверная ссылка");

        var safeUserId = WebUtility.HtmlEncode(userId);
        var safeToken = WebUtility.HtmlEncode(token);

        var html = $$"""
        <!doctype html>
        <html lang="ru">
        <head>
            <meta charset="utf-8" />
            <meta name="viewport" content="width=device-width, initial-scale=1" />
            <title>Сброс пароля</title>
            <style>
                :root {
                    --ti-accent: #FF6B35;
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
                .form {
                    margin-top: 16px;
                    text-align: left;
                }
                label {
                    display: block;
                    font-size: 14px;
                    margin-top: 12px;
                    margin-bottom: 6px;
                    color: var(--ti-muted);
                }
                input {
                    width: 100%;
                    padding: 10px 12px;
                    border: 1px solid var(--ti-border);
                    border-radius: 8px;
                    font-size: 14px;
                }
                button {
                    width: 100%;
                    margin-top: 16px;
                    padding: 12px 16px;
                    border: none;
                    border-radius: 8px;
                    background: var(--ti-accent);
                    color: #fff;
                    font-size: 16px;
                    cursor: pointer;
                }
            </style>
        </head>
        <body>
            <div class="page">
                <div class="card">
                    <div class="brand">TInterest</div>
                    <h1 class="title">Сброс пароля</h1>
                    <form class="form" method="post" action="/api/account/reset-password-form">
                        <input type="hidden" name="UserId" value="{{safeUserId}}">
                        <input type="hidden" name="Token" value="{{safeToken}}">
                        <label for="newPassword">Новый пароль</label>
                        <input id="newPassword" name="NewPassword" type="password" minlength="6" autocomplete="new-password" required>
                        <label for="confirmPassword">Подтверждение пароля</label>
                        <input id="confirmPassword" name="ConfirmPassword" type="password" minlength="6" autocomplete="new-password" required>
                        <button type="submit">Обновить пароль</button>
                    </form>
                </div>
            </div>
        </body>
        </html>
        """;

        return Content(html, "text/html", Encoding.UTF8);
    }

    //
    // Сброс пароля (JSON).
    // 
    [HttpPost("reset-password")]
    [EnableRateLimiting(RateLimitingConfiguration.AuthenticationPolicy)]
    public async Task<IActionResult> ResetPassword([FromBody] PasswordResetDto model)
    {
        var result = await TryResetPasswordAsync(model);
        if (!result.Success)
        {
            if (result.Errors != null)
                return BadRequest(result.Errors);

            return BadRequest(result.Message);
        }

        return Ok(new { message = result.Message });
    }

    //
    // Сброс пароля (форма).
    // 
    [HttpPost("reset-password-form")]
    public async Task<IActionResult> ResetPasswordForm([FromForm] PasswordResetDto model)
    {
        var result = await TryResetPasswordAsync(model);
        if (!result.Success)
        {
            var message = result.Errors != null
                ? string.Join("; ", result.Errors)
                : result.Message;
            return RenderStatusPage("Ошибка сброса пароля", message, isSuccess: false, autoClose: false);
        }

        return RenderStatusPage("Пароль обновлен!", "Теперь можно закрыть вкладку и войти в приложение.", isSuccess: true, autoClose: true);
    }

    private async Task<(bool Success, string Message, string[]? Errors)> TryResetPasswordAsync(PasswordResetDto model)
    {
        if (string.IsNullOrWhiteSpace(model.UserId) || string.IsNullOrWhiteSpace(model.Token))
            return (false, "Неверный запрос", null);

        if (string.IsNullOrWhiteSpace(model.NewPassword))
            return (false, "Пароль не может быть пустым", null);

        if (model.NewPassword != model.ConfirmPassword)
            return (false, "Пароли не совпадают", null);

        var user = await _userManager.FindByIdAsync(model.UserId);
        if (user == null)
            return (false, "Пользователь не найден", null);

        string decodedToken;
        try
        {
            decodedToken = Encoding.UTF8.GetString(WebEncoders.Base64UrlDecode(model.Token));
        }
        catch (Exception)
        {
            return (false, "Неверный токен", null);
        }

        var result = await _userManager.ResetPasswordAsync(user, decodedToken, model.NewPassword);
        if (!result.Succeeded)
            return (false, "Не удалось обновить пароль.", ToUserFriendlyErrors(result.Errors).ToArray());

        return (true, "Пароль успешно обновлен.", null);
    }

    private ContentResult RenderStatusPage(string title, string message, bool isSuccess, bool autoClose)
    {
        var safeTitle = WebUtility.HtmlEncode(title);
        var safeMessage = WebUtility.HtmlEncode(message);
        var statusClass = isSuccess ? "success" : "error";
        var autoCloseScript = autoClose ? "setTimeout(() => { window.close(); }, 2500);" : string.Empty;

        var html = $$"""
        <!doctype html>
        <html lang="ru">
        <head>
            <meta charset="utf-8" />
            <meta name="viewport" content="width=device-width, initial-scale=1" />
            <title>{{safeTitle}}</title>
            <style>
                :root {
                    --ti-accent: #FF6B35;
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
                    <h1 class="title">{{safeTitle}}</h1>
                    <p class="message">{{safeMessage}}</p>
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

    private string ResolvePublicBaseUrl()
    {
        var configured = _config["App:BaseUrl"]?.Trim();
        if (!string.IsNullOrWhiteSpace(configured))
            return configured.TrimEnd('/');

        // For browser-originated requests behind reverse proxy (frontend -> /api),
        // Origin usually carries the correct public host+port (e.g. http://localhost:3000).
        var origin = Request.Headers["Origin"].FirstOrDefault()?.Trim();
        if (Uri.TryCreate(origin, UriKind.Absolute, out var originUri))
            return $"{originUri.Scheme}://{originUri.Authority}";

        var forwardedProto = Request.Headers["X-Forwarded-Proto"].FirstOrDefault()?.Trim();
        var forwardedHostRaw = Request.Headers["X-Forwarded-Host"].FirstOrDefault()?.Trim();
        var forwardedHost = forwardedHostRaw?.Split(',').FirstOrDefault()?.Trim();
        if (!string.IsNullOrWhiteSpace(forwardedHost))
        {
            var proto = string.IsNullOrWhiteSpace(forwardedProto) ? Request.Scheme : forwardedProto;
            return $"{proto}://{forwardedHost}";
        }

        if (Request.Host.HasValue)
            return $"{Request.Scheme}://{Request.Host.Value}";

        return "http://localhost:7031";
    }

    //
    // Генерация JWT токена для авторизованного пользователя.
    // 
    private string GenerateJwtToken(ApplicationUser user, string? accessMode = null)
    {
        var claims = new List<Claim>
        {
            new Claim(ClaimTypes.NameIdentifier, user.Id),
            new Claim(JwtRegisteredClaimNames.Sub, user.Id),
            new Claim(JwtRegisteredClaimNames.Email, user.Email!),
            new Claim(JwtRegisteredClaimNames.UniqueName, user.Nickname),
            new Claim(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString())
        };
        if (!string.IsNullOrWhiteSpace(accessMode))
            claims.Add(new Claim("tinterest_access_mode", accessMode));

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

    private async Task<int> GetNextAutoLoginCounterAsync(string cacheKey)
    {
        var currentCounter = 0;
        var cachedValue = await _cache.GetStringAsync(cacheKey);
        if (!string.IsNullOrWhiteSpace(cachedValue))
        {
            _ = int.TryParse(cachedValue, NumberStyles.Integer, CultureInfo.InvariantCulture, out currentCounter);
        }

        var nextCounter = currentCounter + 1;
        await _cache.SetStringAsync(
            cacheKey,
            nextCounter.ToString(CultureInfo.InvariantCulture),
            new DistributedCacheEntryOptions
            {
                SlidingExpiration = TimeSpan.FromDays(30)
            });

        return currentCounter;
    }

    private static string NormalizeNickname(string? rawNickname)
    {
        if (string.IsNullOrWhiteSpace(rawNickname))
            return string.Empty;

        return $"@{rawNickname.Trim().TrimStart('@')}";
    }
}
