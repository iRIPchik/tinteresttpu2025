using System.ComponentModel.DataAnnotations;

namespace TInterestAPI.Models;

//
// DTO для регистрации пользователя.
// 
public class RegisterDto
{
    //Email пользователя.
    public string Email { get; set; } = string.Empty;

    //Пароль.
    public string Password { get; set; } = string.Empty;
    public string ConfirmPassword { get; set; } = string.Empty;
    //Имя.
    public string FirstName { get; set; } = string.Empty;

    //Фамилия.
    public string LastName { get; set; } = string.Empty;

    //Уникальный никнейм пользователя.
    [RegularExpression(@"^[a-zA-Z0-9_.-]+$", ErrorMessage = "Nickname can only contain English letters, numbers, underscores, dots and hyphens.")]
    public string Nickname { get; set; } = string.Empty;
}

//
// DTO для логина.
// 
public class LoginDto
{
    //Email пользователя.
    public string Email { get; set; } = string.Empty;

    //Пароль.
    public string Password { get; set; } = string.Empty;
}

//
// DTO ответа при успешной аутентификации.
// 
public class AuthResponseDto
{
    //JWT-токен.
    public string Token { get; set; } = string.Empty;

    //ID пользователя.
    public string UserId { get; set; } = string.Empty;

    //Email пользователя.
    public string Email { get; set; } = string.Empty;

    //Никнейм пользователя.
    public string Nickname { get; set; } = string.Empty;
}
