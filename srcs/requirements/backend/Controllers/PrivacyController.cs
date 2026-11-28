using System.ComponentModel.DataAnnotations;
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
    public async Task<IActionResult> DeleteMyAccount([FromBody] DeleteAccountRequest request)
    {
        var currentUser = await userManager.GetUserAsync(User);
        if (currentUser is null)
            return Unauthorized();
        if (!request.Confirm)
            return BadRequest("Confirm that you want to permanently delete your account.");

        // Check the password before deleting anything.
        var verification = await signInManager.CheckPasswordSignInAsync(currentUser, request.Password, lockoutOnFailure: true);
        if (!verification.Succeeded)
            return Unauthorized("Account deletion requires valid password confirmation.");

        var result = await accountDeletionService.DeleteAsync(currentUser);
        if (result.Outcome == PrivacyOutcome.Success)
        {
            // Send confirmation after the deletion commits.
            var sent = await PrivacyEmail.TrySendAsync(emailSender, logger, currentUser.Email,
                "Account deletion", "Your account and personal data were deleted.");
            Response.Headers["X-Privacy-Confirmation-Email"] = sent ? "sent" : "unavailable";
        }
        return ToActionResult(result);
    }

    public sealed record DeleteAccountRequest(bool Confirm, [Required] string Password);

    private IActionResult ToActionResult(PrivacyResult result) => result.Outcome switch
    {
        PrivacyOutcome.Success => Ok(result.Value),
        PrivacyOutcome.NotFound => NotFound(result.Value),
        PrivacyOutcome.Conflict => Conflict(result.Value),
        _ => throw new InvalidOperationException("Unknown privacy operation outcome.")
    };
}
