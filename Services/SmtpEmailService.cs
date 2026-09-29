using Microsoft.Extensions.Options;
using System.Net;
using System.Net.Mail;

namespace NMB_HlabSystem_Backend_.Services
{
    public class SmtpSettings
    {
        public string Host { get; set; } = string.Empty;
        public int Port { get; set; } = 587;
        public string Username { get; set; } = string.Empty;
        public string Password { get; set; } = string.Empty;
        public string FromEmail { get; set; } = string.Empty;
        public string FromName { get; set; } = "Haematology Lab System";
        public bool EnableSsl { get; set; } = true;
        // When set, messages are written as .eml files to this folder instead of being sent.
        public string? PickupDirectory { get; set; }
    }

    public class SmtpEmailService : IEmailService
    {
        private readonly SmtpSettings _settings;

        public SmtpEmailService(IOptions<SmtpSettings> settings)
        {
            _settings = settings.Value;
        }

        public Task SendAsync(string toEmail, string subject, string htmlBody)
            => SendAsync(toEmail, subject, htmlBody, null, null);

        public async Task SendAsync(
            string toEmail,
            string subject,
            string htmlBody,
            string? attachmentName,
            byte[]? attachmentBytes)
        {
            bool usePickup = !string.IsNullOrWhiteSpace(_settings.PickupDirectory);
            if (!usePickup && (string.IsNullOrWhiteSpace(_settings.Host) || string.IsNullOrWhiteSpace(_settings.FromEmail)))
            {
                // Dev / misconfigured SMTP: do not crash the request path.
                return;
            }

            using var client = usePickup
                ? new SmtpClient
                {
                    DeliveryMethod = SmtpDeliveryMethod.SpecifiedPickupDirectory,
                    PickupDirectoryLocation = Directory.CreateDirectory(_settings.PickupDirectory!).FullName
                }
                : new SmtpClient(_settings.Host, _settings.Port)
                {
                    Credentials = new NetworkCredential(_settings.Username, _settings.Password),
                    EnableSsl = _settings.EnableSsl
                };

            using var message = new MailMessage
            {
                From = new MailAddress(_settings.FromEmail, _settings.FromName),
                Subject = subject,
                Body = htmlBody,
                IsBodyHtml = true
            };
            message.To.Add(toEmail);

            if (attachmentBytes is { Length: > 0 } && !string.IsNullOrWhiteSpace(attachmentName))
            {
            message.Attachments.Add(new Attachment(
                new MemoryStream(attachmentBytes),
                attachmentName,
                attachmentName.EndsWith(".pdf", StringComparison.OrdinalIgnoreCase)
                    ? System.Net.Mime.MediaTypeNames.Application.Pdf
                    : System.Net.Mime.MediaTypeNames.Application.Octet));
            }

            await client.SendMailAsync(message);
        }
    }
}
