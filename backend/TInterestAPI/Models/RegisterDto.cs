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
    // Optional leading '@' is allowed; no internal '@' (backend will normalize to "@nickname").
    [System.ComponentModel.DataAnnotations.RegularExpression(@"^@?[A-Za-z0-9_.-]+$", ErrorMessage = "Никнейм может содержать только латиницу, цифры и символы _.- (символ @ допускается только в начале)")]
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

    //URL аватара.
    public string? AvatarUrl { get; set; }

    //Пройдена ли анкета (онбординг).
    public bool IsOnboardingCompleted { get; set; }
}
