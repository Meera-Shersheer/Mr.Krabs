using System.ComponentModel.DataAnnotations;
using System.Net.Mail;
using backend.Models;
using backend.Privacy;
using backend.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;

namespace backend.Controllers;

[Authorize]
[ApiController]
[Route("api/privacy")]
public class PrivacyController(
    UserManager<ApplicationUser> userManager,
    AccountDeletionService accountDeletionService,
    SignInManager<ApplicationUser> signInManager,
    IEmailSender emailSender,
    ILogger<PrivacyController> logger) : ControllerBase
{
    [HttpDelete("account")]
    [RequestSizeLimit(16 * 1024)]
    public async Task<IActionResult> DeleteMyAccount([FromQuery] Guid requestId, [FromBody] DeleteAccountRequest request)
    {
        Response.Headers.CacheControl = "no-store";
        var currentUser = await userManager.GetUserAsync(User);
        if (currentUser is null)
            return Unauthorized();
        if (!request.Confirm)
            return BadRequest("Confirm that you want to permanently delete your account.");
        if (requestId == Guid.Empty)
            return StatusCode(StatusCodes.Status403Forbidden, "An approved account deletion request is required.");

        // Check the password before deleting anything.
        var verification = await signInManager.CheckPasswordSignInAsync(currentUser, request.Password, lockoutOnFailure: true);
        if (!verification.Succeeded)
            return Unauthorized("Account deletion requires valid password confirmation.");

        var result = await accountDeletionService.DeleteAsync(currentUser, requestId);
        if (result.Outcome == PrivacyOutcome.Success)
        {
            // Send confirmation after the deletion commits.
            var sent = await SendDeletionEmailAsync(currentUser.Email);
            Response.Headers["X-Privacy-Confirmation-Email"] = sent ? "sent" : "unavailable";
        }
        return ToActionResult(result);
    }

    private async Task<bool> SendDeletionEmailAsync(string? address)
    {
        if (string.IsNullOrWhiteSpace(address))
        {
            logger.LogWarning("An account deletion confirmation could not be sent because the account has no email address.");
            return false;
        }

        try
        {
            await emailSender.SendEmailAsync(address, "Account deletion", "Your account and personal data were deleted.");
            return true;
        }
        catch (Exception error) when (error is SmtpException or InvalidOperationException or FormatException or ArgumentException)
        {
            logger.LogWarning("An account deletion confirmation could not be sent ({ErrorType}).", error.GetType().Name);
            return false;
        }
    }

    public sealed record DeleteAccountRequest(bool Confirm, [Required] string Password);

    private IActionResult ToActionResult(PrivacyResult result) => result.Outcome switch
    {
        PrivacyOutcome.Success => Ok(result.Value),
        PrivacyOutcome.NotFound => NotFound(result.Value),
        PrivacyOutcome.Conflict => Conflict(result.Value),
        PrivacyOutcome.Forbidden => StatusCode(StatusCodes.Status403Forbidden, result.Value),
        _ => throw new InvalidOperationException("Unknown privacy operation outcome.")
    };
}
