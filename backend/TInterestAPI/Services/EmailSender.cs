using MailKit.Net.Smtp;
using MailKit.Security;
using Microsoft.Extensions.Options;
using MimeKit;
using TInterestAPI.Models;

namespace TInterestAPI.Services;

//
// Сервис для отправки email.
// Реализует интерфейс ICustomEmailSender.
// 
public class EmailSender : ICustomEmailSender
{
    private readonly SmtpSettings _settings;

    //
    // Конструктор, получает настройки SMTP через IOptions.
    // 
    // name="settings" Настройки SMTP
    public EmailSender(IOptions<SmtpSettings> settings)
    {
        _settings = settings.Value;
    }

    //
    // Отправка письма для подтверждения email пользователя.
    // 
    // name="email" Email получателя
    // name="callbackUrl" Ссылка для подтверждения
    public async Task SendConfirmationAsync(string email, string callbackUrl)
    {
        var message = new MimeMessage();

        // От кого письмо
        var fromAddress = string.IsNullOrWhiteSpace(_settings.Username)
            ? "no-reply@tinterest.local"
            : _settings.Username;
        message.From.Add(new MailboxAddress("T-Interest", fromAddress));

        // Кому письмо
        message.To.Add(MailboxAddress.Parse(email));

        message.Subject = "TInterest — Подтверждение email";

        // Тело письма в HTML с красивой версткой
        var bodyBuilder = new BodyBuilder
        {
            HtmlBody = $"""
    <!DOCTYPE html>
    <html lang="ru">
    <head>
        <meta charset="UTF-8">
        <title>Подтверждение email</title>
    </head>
    <body style="font-family: Arial, sans-serif; max-width: 600px; margin: 20px auto; padding: 20px; border: 1px solid #ddd; border-radius: 10px; background: #f9f9f9;">
            <h2 style="color: #ff6b35;">TInterest</h2>
            <p>Спасибо за регистрацию!</p>
            <p>Подтвердите ваш email, чтобы войти:</p>
            <div style="text-align: center; margin: 30px 0;">
                <a href="{callbackUrl}" style="background:#ff6b35; color:white; padding:15px 35px; text-decoration:none; border-radius:8px; font-size:18px; font-weight:bold;">
                    Подтвердить email
                </a>
            </div>
            <p>Или перейдите по ссылке:<br><a href="{callbackUrl}">{callbackUrl}</a></p>
            <hr>
            <small style="color:#666;">Если вы не регистрировались — просто проигнорируйте это письмо.</small>
        </div>
    </body>
    </html>
    """
        };

        message.Body = bodyBuilder.ToMessageBody();

        // Отправка письма через SMTP
        using var client = new SmtpClient();
        client.Timeout = 10000;
        var socketOptions = _settings.Port == 465
            ? SecureSocketOptions.SslOnConnect
            : SecureSocketOptions.StartTlsWhenAvailable;

        await client.ConnectAsync(_settings.Host, _settings.Port, socketOptions);

        // Allow local SMTP catchers (MailHog/smtp4dev) with no auth.
        if (!string.IsNullOrWhiteSpace(_settings.Username))
        {
            await client.AuthenticateAsync(_settings.Username, _settings.Password);
        }
        await client.SendAsync(message);
        await client.DisconnectAsync(true);
    }

    //
    // Отправка письма для сброса пароля пользователя.
    // 
    // name="email" Email получателя
    // name="callbackUrl" Ссылка для сброса пароля
    public async Task SendPasswordResetAsync(string email, string callbackUrl)
    {
        var message = new MimeMessage();

        // От кого письмо
        var fromAddress = string.IsNullOrWhiteSpace(_settings.Username)
            ? "no-reply@tinterest.local"
            : _settings.Username;
        message.From.Add(new MailboxAddress("T-Interest", fromAddress));

        // Кому письмо
        message.To.Add(MailboxAddress.Parse(email));

        message.Subject = "TInterest - Сброс пароля";

        var bodyBuilder = new BodyBuilder
        {
            HtmlBody = $"""
            <!DOCTYPE html>
            <html lang="ru">
            <head>
                <meta charset="UTF-8">
                <title>Сброс пароля</title>
            </head>
            <body style="font-family: Arial, sans-serif; max-width: 600px; margin: 20px auto; padding: 20px; border: 1px solid #ddd; border-radius: 10px; background: #ff6b35;">
                    <h2 style="color: #ff6b35;">TInterest</h2>
                    <p>Запрос на сброс пароля получен.</p>
                    <p>Чтобы задать новый пароль, перейдите по ссылке:</p>
                    <div style="text-align: center; margin: 30px 0;">
                        <a href="{callbackUrl}" style="background:#ff6b35; color:white; padding:15px 35px; text-decoration:none; border-radius:8px; font-size:18px; font-weight:bold;">
                            Сбросить пароль
                        </a>
                    </div>
                    <p>Или перейдите по ссылке:<br><a href="{callbackUrl}">{callbackUrl}</a></p>
                    <hr>
                    <small style="color:#666;">Если вы не запрашивали сброс пароля - просто проигнорируйте это письмо.</small>
                </div>
            </body>
            </html>
            """
        };

        message.Body = bodyBuilder.ToMessageBody();

        // Отправка письма через SMTP
        using var client = new SmtpClient();
        client.Timeout = 10000;
        var socketOptions = _settings.Port == 465
            ? SecureSocketOptions.SslOnConnect
            : SecureSocketOptions.StartTlsWhenAvailable;

        await client.ConnectAsync(_settings.Host, _settings.Port, socketOptions);

        if (!string.IsNullOrWhiteSpace(_settings.Username))
        {
            await client.AuthenticateAsync(_settings.Username, _settings.Password);
        }
        await client.SendAsync(message);
        await client.DisconnectAsync(true);
    }
}
