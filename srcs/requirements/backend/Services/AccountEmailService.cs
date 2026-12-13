using System.Net.Mail;
using System.Text;
using System.Text.Encodings.Web;
using backend.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.WebUtilities;

namespace backend.Services;

public sealed class AccountEmailService(
    UserManager<ApplicationUser> _userManager,
    IEmailSender _emailSender,
    IConfiguration _config,
    IWebHostEnvironment _environment,
    ILogger<AccountEmailService> _logger)
{
    public const string ConfirmationPath = "/api/auth/confirm-email";
    public const string PasswordResetPath = "/api/auth/reset-password";

    public async Task<bool> SendConfirmationEmailAsync(ApplicationUser user)
    {
        try
        {
            var token = await _userManager.GenerateEmailConfirmationTokenAsync(user);
            var encodedToken = WebEncoders.Base64UrlEncode(Encoding.UTF8.GetBytes(token));
            var link = HtmlEncoder.Default.Encode(BuildEmailLink(ConfirmationPath, user.Id, encodedToken));
            var htmlMessage = $$"""
                <p>Confirm your email address to finish setting up your Financial Tracker account.</p>
                <p><a href="{{link}}">Confirm email address</a></p>
                <p>If you did not request an account, you can ignore this email.</p>
                """;

            await _emailSender.SendEmailAsync(
                user.Email!,
                "Confirm your Financial Tracker account",
                htmlMessage);
            return true;
        }
        catch (Exception exception) when (
            exception is SmtpException or InvalidOperationException or FormatException or ArgumentException)
        {
            _logger.LogError(exception, "Failed to send an email confirmation message.");
            return false;
        }
    }

    public async Task<bool> SendPasswordResetEmailAsync(ApplicationUser user)
    {
        try
        {
            var token = await _userManager.GeneratePasswordResetTokenAsync(user);
            var encodedToken = WebEncoders.Base64UrlEncode(Encoding.UTF8.GetBytes(token));
            var link = HtmlEncoder.Default.Encode(BuildEmailLink(PasswordResetPath, user.Id, encodedToken));
            var htmlMessage = $$"""
                <p>Use this link to choose a new password for your Financial Tracker account.</p>
                <p><a href="{{link}}">Reset password</a></p>
                <p>If you did not request a password reset, you can ignore this email.</p>
                """;

            await _emailSender.SendEmailAsync(
                user.Email!,
                "Reset your Financial Tracker password",
                htmlMessage);
            return true;
        }
        catch (Exception exception) when (
            exception is SmtpException or InvalidOperationException or FormatException or ArgumentException)
        {
            _logger.LogError(exception, "Failed to send a password reset message.");
            return false;
        }
    }

    public async Task<bool> SendAccountSetupEmailAsync(ApplicationUser user)
    {
        try
        {
            var confirmationToken = await _userManager.GenerateEmailConfirmationTokenAsync(user);
            var resetToken = await _userManager.GeneratePasswordResetTokenAsync(user);
            var confirmationLink = HtmlEncoder.Default.Encode(BuildEmailLink(
                ConfirmationPath, user.Id,
                WebEncoders.Base64UrlEncode(Encoding.UTF8.GetBytes(confirmationToken))));
            var passwordLink = HtmlEncoder.Default.Encode(BuildEmailLink(
                PasswordResetPath, user.Id,
                WebEncoders.Base64UrlEncode(Encoding.UTF8.GetBytes(resetToken))));
            var htmlMessage = $$"""
                <p>An administrator created a Financial Tracker account for you.</p>
                <p><a href="{{confirmationLink}}">Confirm your email address</a></p>
                <p><a href="{{passwordLink}}">Choose your password</a></p>
                <p>If you did not expect this account, you can ignore this email.</p>
                """;

            await _emailSender.SendEmailAsync(
                user.Email!,
                "Finish setting up your Financial Tracker account",
                htmlMessage);
            return true;
        }
        catch (Exception exception) when (
            exception is SmtpException or InvalidOperationException or FormatException or ArgumentException)
        {
            _logger.LogError(exception, "Failed to send an account setup message.");
            return false;
        }
    }

    private string BuildEmailLink(string path, string userId, string token)
    {
        var configuredOrigin = _config["Email:PublicOrigin"] ?? _config["Authentication:Google:PublicOrigin"];
        if (string.IsNullOrWhiteSpace(configuredOrigin) && _environment.IsDevelopment())
        {
            configuredOrigin = "http://localhost:5231";
        }

        if (!Uri.TryCreate(configuredOrigin, UriKind.Absolute, out var origin) ||
            (origin.Scheme != Uri.UriSchemeHttps && !(origin.Scheme == Uri.UriSchemeHttp && origin.IsLoopback)) ||
            origin.AbsolutePath != "/" || origin.UserInfo.Length > 0 ||
            origin.Query.Length > 0 || origin.Fragment.Length > 0)
        {
            throw new InvalidOperationException("Email:PublicOrigin must be a public HTTPS origin or a local HTTP origin.");
        }

        var link = new Uri(origin, path);
        return QueryHelpers.AddQueryString(link.AbsoluteUri, new Dictionary<string, string?>
        {
            ["userId"] = userId,
            ["token"] = token
        });
    }

}
