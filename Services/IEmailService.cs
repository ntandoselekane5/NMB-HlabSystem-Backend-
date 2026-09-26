namespace NMB_HlabSystem_Backend_.Services
{
    public interface IEmailService
    {
        Task SendAsync(string toEmail, string subject, string htmlBody);

        Task SendAsync(
            string toEmail,
            string subject,
            string htmlBody,
            string? attachmentName,
            byte[]? attachmentBytes);
    }
}
