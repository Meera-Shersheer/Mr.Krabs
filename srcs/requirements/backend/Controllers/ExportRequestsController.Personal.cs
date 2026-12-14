using backend.Privacy;
using Microsoft.AspNetCore.Mvc;

namespace backend.Controllers;

public sealed partial class ExportRequestsController
{
    [HttpPost("api/privacy/account/deletion-requests")]
    [RequestSizeLimit(4096)]
    public async Task<IActionResult> RequestAccountDeletion()
    {
        var currentUser = await _userManager.GetUserAsync(User);
        if (currentUser is null)
            return Unauthorized();

        return await SaveRequestAsync(currentUser, ExportRequest.DeletionPurpose, ExportRequest.DeletionFormat);
    }

    [HttpGet("api/privacy/personal-data")]
    public Task<IActionResult> Personal([FromQuery] Guid requestId, [FromQuery] string? format,
        [FromServices] PersonalDataExportService personalExport) =>
        DownloadApprovedReportAsync(requestId, "personal", format, (user, _) => personalExport.ExportAsync(user));
}
