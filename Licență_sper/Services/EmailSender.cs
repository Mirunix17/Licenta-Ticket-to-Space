using MailKit.Net.Smtp;
using MailKit.Security;
using Microsoft.AspNetCore.Identity.UI.Services;
using MimeKit;

namespace Licență_sper.Services
{
    public class EmailSender : IEmailSender
    {
        private readonly IConfiguration _config;

        public EmailSender(IConfiguration config)
        {
            _config = config;
        }

        public async Task SendEmailAsync(string email, string subject, string htmlMessage)
        {
            var settings = _config.GetSection("EmailSettings");
            var senderEmail = settings["SenderEmail"];
            var smtpHost = settings["SmtpHost"];
            var smtpPort = settings["SmtpPort"];
            var password = settings["Password"];
            if (string.IsNullOrWhiteSpace(senderEmail))
                throw new InvalidOperationException("EmailSettings:SenderEmail is not configured.");
            if (string.IsNullOrWhiteSpace(smtpHost))
                throw new InvalidOperationException("EmailSettings:SmtpHost is not configured.");
            if (string.IsNullOrWhiteSpace(smtpPort))
                throw new InvalidOperationException("EmailSettings:SmtpPort is not configured.");
            if (string.IsNullOrWhiteSpace(password))
                throw new InvalidOperationException("EmailSettings:Password is not configured.");

            var message = new MimeMessage();
            message.From.Add(new MailboxAddress(
                settings["SenderName"],
                senderEmail));
            message.To.Add(MailboxAddress.Parse(email));
            message.Subject = subject;
            message.Body = new TextPart("html") { Text = htmlMessage };

            using var client = new SmtpClient();
            await client.ConnectAsync(smtpHost,
                int.Parse(smtpPort, System.Globalization.CultureInfo.InvariantCulture),
                SecureSocketOptions.StartTls);
            await client.AuthenticateAsync(senderEmail, password);
            await client.SendAsync(message);
            await client.DisconnectAsync(true);
        }
    }
}
