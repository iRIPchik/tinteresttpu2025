namespace TInterestAPI.Services;

//
// Интерфейс для сервиса отправки email.
// 
public interface ICustomEmailSender
{
    //
    // Отправка письма для подтверждения email пользователя.
    // 
    // name="email" Email получателя 
    // name="callbackUrl" Ссылка для подтверждения email 
    Task SendConfirmationAsync(string email, string callbackUrl);

    //
    // Отправка письма для сброса пароля пользователя.
    // 
    // name="email" Email получателя 
    // name="callbackUrl" Ссылка для сброса пароля
    Task SendPasswordResetAsync(string email, string callbackUrl);
}
