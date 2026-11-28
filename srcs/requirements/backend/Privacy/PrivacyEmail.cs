using backend.Services;

namespace backend.Privacy;

public sealed class PrivacyEmail(IEmailSender emailSender, ILogger<PrivacyEmail> logger)
{
    internal async Task<bool> SendAsync(string? email, string subject, string message, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(email))
            return false;

        try
        {
            await emailSender.SendEmailAsync(email, subject, message, cancellationToken);
            return true;
        }
        catch (Exception error) when (error is System.Net.Mail.SmtpException or
            InvalidOperationException or ArgumentException or FormatException or OperationCanceledException)
        {
            // Addresses, transport details, and credentials do not belong in the log.
            logger.LogWarning("A privacy confirmation email could not be delivered.");
            return false;
        }
    }
}
