using System.Net;
using System.Net.Mail;

namespace IdentityMail.Web.Services;

public class SmtpEmailService : IEmailService
{
    private readonly IConfiguration _configuration;
    private readonly ILogger<SmtpEmailService> _logger;
    private readonly IHostEnvironment _environment;

    public SmtpEmailService(IConfiguration configuration, ILogger<SmtpEmailService> logger, IHostEnvironment environment)
    {
        _configuration = configuration;
        _logger = logger;
        _environment = environment;
    }

    public async Task<bool> SendEmailAsync(string toEmail, string subject, string body, bool isHtml = true)
    {
        if (_environment.IsDevelopment())
        {
            _logger.LogInformation("[DEV E-POSTA] Alıcı: {ToEmail} | Konu: {Subject}\n{Body}", toEmail, subject, body);
            return true;
        }

        var smtpServer = _configuration["EmailSettings:SmtpServer"];
        var portValue = _configuration["EmailSettings:Port"];
        var senderEmail = _configuration["EmailSettings:SenderEmail"];
        var senderPassword = _configuration["EmailSettings:Password"];
        var senderName = _configuration["EmailSettings:SenderName"];

        if (string.IsNullOrWhiteSpace(smtpServer) ||
            !int.TryParse(portValue, out var port) || port is < 1 or > 65535 ||
            string.IsNullOrWhiteSpace(senderEmail) ||
            string.IsNullOrWhiteSpace(senderPassword) ||
            string.IsNullOrWhiteSpace(senderName))
        {
            _logger.LogError("SMTP configuration is incomplete. Email was not sent.");
            return false;
        }

        try
        {
            using var client = new SmtpClient(smtpServer, port)
            {
                Credentials = new NetworkCredential(senderEmail, senderPassword),
                EnableSsl = true,
                DeliveryMethod = SmtpDeliveryMethod.Network,
                Timeout = 15000
            };

            using var mailMessage = new MailMessage
            {
                From = new MailAddress(senderEmail, senderName),
                Subject = subject,
                Body = body,
                IsBodyHtml = isHtml
            };

            mailMessage.To.Add(toEmail);
            await client.SendMailAsync(mailMessage);
            return true;
        }
        catch (Exception ex) when (ex is SmtpException or InvalidOperationException or ArgumentException)
        {
            _logger.LogError(ex, "SMTP delivery failed. The recipient address is intentionally omitted from logs.");
            return false;
        }
    }
}
