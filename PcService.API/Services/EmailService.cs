using System.Net;
using System.Net.Mail;

namespace PCService.API.Services
{
    public sealed class EmailService
    {
        private readonly string _host;
        private readonly int _port;
        private readonly string _username;
        private readonly string _password;
        private readonly string _fromName;
        private readonly bool _enableSsl;

        public EmailService(IConfiguration configuration)
        {
            _host = configuration["Smtp:Host"]?.Trim() ?? string.Empty;
            _port = int.TryParse(configuration["Smtp:Port"], out var p) && p > 0 ? p : 587;
            _username = configuration["Smtp:Username"]?.Trim() ?? string.Empty;
            _password = configuration["Smtp:Password"] ?? string.Empty;
            _fromName = configuration["Smtp:FromName"]?.Trim() ?? "PC Services System";
            _enableSsl = !bool.TryParse(configuration["Smtp:EnableSsl"], out var ssl) || ssl;
        }

        public bool IsConfigured =>
            !string.IsNullOrWhiteSpace(_host) &&
            !string.IsNullOrWhiteSpace(_username) &&
            !string.IsNullOrWhiteSpace(_password);

        public async Task<(bool Sent, string? Error)> SendEmailAsync(string toEmail, string subject, string body)
        {
            if (string.IsNullOrWhiteSpace(toEmail))
                return (false, "Recipient email is empty.");
            if (!IsConfigured)
                return (false, "SMTP is not configured in appsettings.json.");

            try
            {
                using var client = new SmtpClient(_host, _port)
                {
                    Credentials = new NetworkCredential(_username, _password),
                    EnableSsl = _enableSsl
                };
                using var mail = new MailMessage
                {
                    From = new MailAddress(_username, _fromName),
                    Subject = subject,
                    Body = body,
                    IsBodyHtml = false
                };
                mail.To.Add(toEmail.Trim());
                await client.SendMailAsync(mail);
                return (true, null);
            }
            catch (Exception ex)
            {
                return (false, ex.Message);
            }
        }
    }
}
