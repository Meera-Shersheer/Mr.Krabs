using System.ComponentModel.DataAnnotations;
using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Mvc;

namespace fintracker.API.Controllers;

public partial class AuthController
{
    private const string PasswordResetPath = "/api/auth/reset-password";

    [HttpGet("reset-password")]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public IActionResult OpenPasswordResetLink(
        [FromQuery, Required] string userId, [FromQuery, Required, StringLength(4096)] string token)
    {
        // Opening the link only shows the form, including when a mail scanner follows it.
        return PasswordResetForm(userId, token, "Enter your new password.");
    }

    [HttpPost("reset-password/browser")]
    [Consumes("application/x-www-form-urlencoded")]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<IActionResult> ResetPasswordFromBrowser(
        [FromForm, Required] string userId, [FromForm, Required, StringLength(4096)] string token,
        [FromForm] string? newPassword)
    {
        if (string.IsNullOrWhiteSpace(newPassword) || newPassword.Length > 100)
        {
            return PasswordResetForm(userId, token, "Enter a password with at most 100 characters.",
                StatusCodes.Status400BadRequest);
        }

        var user = await _userManager.FindByIdAsync(userId);
        var result = await ResetUserPasswordAsync(user, token, newPassword);
        return result switch
        {
            OkObjectResult => EmailActionPage("Password reset", "You can now sign in with your new password."),
            ObjectResult { Value: ValidationProblemDetails validation } => PasswordResetForm(userId, token,
                string.Join(" ", validation.Errors.Values.SelectMany(errors => errors)), StatusCodes.Status400BadRequest),
            BadRequestObjectResult => EmailActionPage("Reset link unavailable",
                "This link is invalid or expired. Request a new password reset email.", StatusCodes.Status400BadRequest),
            _ => EmailActionPage("Password reset unavailable", "Try again later.", StatusCodes.Status500InternalServerError)
        };
    }

    private ContentResult PasswordResetForm(string userId, string token, string message, int status = StatusCodes.Status200OK)
    {
        var form = $$"""
            <form method="post" action="{{PasswordResetPath}}/browser">
                <input type="hidden" name="UserId" value="{{HtmlEncoder.Default.Encode(userId)}}">
                <input type="hidden" name="Token" value="{{HtmlEncoder.Default.Encode(token)}}">
                <label for="new-password">New password</label>
                <input id="new-password" name="NewPassword" type="password" autocomplete="new-password"
                    minlength="{{_userManager.Options.Password.RequiredLength}}" maxlength="100" required>
                <button type="submit">Reset password</button>
            </form>
            """;
        return EmailActionPage("Reset your password", message, status, form);
    }
}
