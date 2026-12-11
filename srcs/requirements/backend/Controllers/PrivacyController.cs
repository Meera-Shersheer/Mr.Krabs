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
public class PrivacyController : ControllerBase
{
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly AccountDeletionService _accountDeletionService;
    private readonly SignInManager<ApplicationUser> _signInManager;
    private readonly IEmailSender _emailSender;
    private readonly ILogger<PrivacyController> _logger;

    public PrivacyController(
        UserManager<ApplicationUser> userManager,
        AccountDeletionService accountDeletionService,
        SignInManager<ApplicationUser> signInManager,
        IEmailSender emailSender,
        ILogger<PrivacyController> logger)
    {
        _userManager = userManager;
        _accountDeletionService = accountDeletionService;
        _signInManager = signInManager;
        _emailSender = emailSender;
        _logger = logger;
    }

    [HttpDelete("account")]
    [RequestSizeLimit(16 * 1024)]
    public async Task<IActionResult> DeleteMyAccount([FromQuery] Guid requestId, [FromBody] DeleteAccountRequest request)
    {
        Response.Headers.CacheControl = "no-store";
        var currentUser = await _userManager.GetUserAsync(User);
        if (currentUser is null)
            return Unauthorized();
        if (!request.Confirm)
            return BadRequest("Confirm that you want to permanently delete your account.");
        if (requestId == Guid.Empty)
            return StatusCode(StatusCodes.Status403Forbidden, "An approved account deletion request is required.");

        if (!await _userManager.HasPasswordAsync(currentUser))
            return Conflict("Set a password through the authentication module before confirming account deletion.");
        if (string.IsNullOrWhiteSpace(request.Password))
            return BadRequest("Enter your current password to confirm account deletion.");

        // Verify the current password and keep the normal sign-in lockout rules.
        var passwordCheck = await _signInManager.CheckPasswordSignInAsync(
            currentUser, request.Password, lockoutOnFailure: true);
        if (!passwordCheck.Succeeded)
            return Unauthorized("Account deletion requires valid password confirmation.");

        var confirmationAddress = currentUser.Email;
        var deletionResult = await _accountDeletionService.DeleteAsync(currentUser, requestId);
        if (deletionResult.Outcome != PrivacyOutcome.Success)
            return ToActionResult(deletionResult);

        // Email is attempted only after the database transaction commits.
        var emailSent = await SendDeletionEmailAsync(confirmationAddress);
        Response.Headers["X-Privacy-Confirmation-Email"] = emailSent ? "sent" : "unavailable";
        return ToActionResult(deletionResult);
    }

    private async Task<bool> SendDeletionEmailAsync(string? address)
    {
        if (string.IsNullOrWhiteSpace(address))
        {
            _logger.LogWarning("An account deletion confirmation could not be sent because the account has no email address.");
            return false;
        }

        try
        {
            await _emailSender.SendEmailAsync(address, "Account deletion", "Your account and personal data were deleted.");
            return true;
        }
        catch (Exception error) when (error is SmtpException or InvalidOperationException or FormatException or ArgumentException)
        {
            _logger.LogWarning("An account deletion confirmation could not be sent ({ErrorType}).", error.GetType().Name);
            return false;
        }
    }

    public sealed record DeleteAccountRequest(bool Confirm, string? Password);

    private IActionResult ToActionResult(PrivacyResult result) => result.Outcome switch
    {
        PrivacyOutcome.Success => Ok(result.Value),
        PrivacyOutcome.NotFound => NotFound(result.Value),
        PrivacyOutcome.Conflict => Conflict(result.Value),
        PrivacyOutcome.Forbidden => StatusCode(StatusCodes.Status403Forbidden, result.Value),
        _ => throw new InvalidOperationException("Unknown privacy operation outcome.")
    };
}
