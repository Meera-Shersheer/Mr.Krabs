using backend.Privacy;
using Microsoft.AspNetCore.Mvc;

namespace backend.Controllers;

public sealed partial class ExportRequestsController
{
    [HttpPost("api/privacy/account/deletion-requests")]
    [RequestSizeLimit(4096)]
    public async Task<IActionResult> RequestAccountDeletion()
    {
        var user = await users.GetUserAsync(User);
        if (user is null)
            return Unauthorized();

        return await CreateRequestAsync(user, ExportRequest.DeletionPurpose, ExportRequest.DeletionFormat);
    }

    [HttpGet("api/privacy/personal-data")]
    public Task<IActionResult> Personal([FromQuery] Guid requestId, [FromQuery] string? format,
        [FromServices] PersonalDataExportService personalExport) =>
        DownloadAsync(requestId, "personal", format, (user, _) => personalExport.ExportAsync(user));
}
