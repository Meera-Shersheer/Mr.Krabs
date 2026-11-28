using backend.Services;

namespace backend.Privacy;

internal static class PrivacyEmail
{
    internal static async Task<bool> TrySendAsync(IEmailSender emailSender, ILogger logger, string? email,
        string subject, string message, CancellationToken cancellationToken = default)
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
