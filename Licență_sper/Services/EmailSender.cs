using MailKit.Net.Smtp;
using MailKit.Security;
using Microsoft.AspNetCore.Identity.UI.Services;
using MimeKit;

namespace Licență_sper.Services
{
    /// <summary>
    /// Excepție specializată pentru eșecuri la trimiterea email-urilor — paginile Identity
    /// o prind și afișează un mesaj user-friendly în loc de un 500 Internal Server Error.
    /// </summary>
    public class EmailSendException : Exception
    {
        public EmailSendException(string message, Exception? inner = null) : base(message, inner) { }
    }

    public class EmailSender : IEmailSender
    {
        private readonly IConfiguration _config;
        private readonly ILogger<EmailSender> _logger;

        // Timeout rezonabil pentru SMTP — Gmail SMTP răspunde de obicei <2s, dar la
        // primele email-uri de pe un IP nou (Render/Azure) pot fi întârzieri >10s.
        private static readonly TimeSpan SmtpTimeout = TimeSpan.FromSeconds(15);

        public EmailSender(IConfiguration config, ILogger<EmailSender> logger)
        {
            _config = config;
            _logger = logger;
        }

        public async Task SendEmailAsync(string email, string subject, string htmlMessage)
        {
            var settings = _config.GetSection("EmailSettings");
            var senderEmail = settings["SenderEmail"];
            var smtpHost = settings["SmtpHost"];
            var smtpPort = settings["SmtpPort"];
            var password = settings["Password"];

            if (string.IsNullOrWhiteSpace(senderEmail) ||
                string.IsNullOrWhiteSpace(smtpHost) ||
                string.IsNullOrWhiteSpace(smtpPort) ||
                string.IsNullOrWhiteSpace(password))
            {
                _logger.LogError("EmailSettings incomplete (sender/smtpHost/smtpPort/password lipsă). Email către {Recipient} NU a fost trimis.", email);
                throw new EmailSendException("Email service is not configured. Please contact support.");
            }

            var message = new MimeMessage();
            message.From.Add(new MailboxAddress(settings["SenderName"], senderEmail));
            message.To.Add(MailboxAddress.Parse(email));
            message.Subject = subject;
            message.Body = new TextPart("html") { Text = htmlMessage };

            using var client = new SmtpClient { Timeout = (int)SmtpTimeout.TotalMilliseconds };
            try
            {
                await client.ConnectAsync(smtpHost,
                    int.Parse(smtpPort, System.Globalization.CultureInfo.InvariantCulture),
                    SecureSocketOptions.StartTls);
                await client.AuthenticateAsync(senderEmail, password);
                await client.SendAsync(message);
                await client.DisconnectAsync(true);
            }
            catch (Exception ex)
            {
                // Log structured ca să putem identifica pattern-ul în prod (Gmail rate limit / bad credentials / DNS / etc.)
                _logger.LogError(ex, "Eșec trimitere email către {Recipient}: {Message}", email, ex.Message);
                // Asigurăm disconnect best-effort înainte să propagăm.
                try { if (client.IsConnected) await client.DisconnectAsync(true); } catch { /* ignore */ }
                throw new EmailSendException("Could not send confirmation email. Please try again or contact support.", ex);
            }
        }
    }
}
