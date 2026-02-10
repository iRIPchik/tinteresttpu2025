namespace TInterestAPI.Models;

//
// Настройки SMTP для отправки email.
// 
public class SmtpSettings
{
    //SMTP сервер (например, smtp.gmail.com).
    public string Host { get; set; } = "smtp.gmail.com";

    //Порт SMTP (обычно 465 для SSL).
    public int Port { get; set; } = 465;

    //Имя пользователя для SMTP.
    public string Username { get; set; } = "";

    //Пароль для SMTP.
    public string Password { get; set; } = "";
}
