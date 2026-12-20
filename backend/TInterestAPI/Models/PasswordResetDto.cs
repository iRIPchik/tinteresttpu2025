namespace TInterestAPI.Models;

//
// DTO для запроса сброса пароля.
// 
public class PasswordResetRequestDto
{
    //Email пользователя.
    public string Email { get; set; } = string.Empty;
}

//
// DTO для сброса пароля.
// 
public class PasswordResetDto
{
    //ID пользователя.
    public string UserId { get; set; } = string.Empty;

    //Токен сброса пароля (Base64Url).
    public string Token { get; set; } = string.Empty;

    //Новый пароль.
    public string NewPassword { get; set; } = string.Empty;

    //Подтверждение пароля.
    public string ConfirmPassword { get; set; } = string.Empty;
}
