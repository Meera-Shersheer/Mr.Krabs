using System.Text.Json;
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
    ImportService importService) : ControllerBase
{
    [HttpPost("import")]
    [RequestSizeLimit(BackupLimits.MaxRequestBytes)]
    public async Task<IActionResult> ImportMyData([FromQuery] string mode, [FromBody] JsonElement data,
        [FromQuery] string? conflictMode = null)
    {
        var currentUser = await userManager.GetUserAsync(User);
        if (currentUser is null)
            return Unauthorized();

        return ToActionResult(await importService.ImportAsync(currentUser, mode, data, conflictMode));
    }

    private IActionResult ToActionResult(PrivacyResult result) => result.Outcome switch
    {
        PrivacyOutcome.Success => Ok(result.Value),
        PrivacyOutcome.Invalid => BadRequest(result.Value),
        PrivacyOutcome.NotFound => NotFound(result.Value),
        PrivacyOutcome.Conflict => Conflict(result.Value),
        PrivacyOutcome.Unavailable => StatusCode(StatusCodes.Status503ServiceUnavailable, result.Value),
        _ => throw new InvalidOperationException("Unknown privacy operation outcome.")
    };
}
