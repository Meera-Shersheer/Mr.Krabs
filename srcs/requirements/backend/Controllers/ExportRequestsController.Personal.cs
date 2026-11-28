using backend.Privacy;
using Microsoft.AspNetCore.Mvc;

namespace backend.Controllers;

public sealed partial class ExportRequestsController
{
    [HttpGet("api/privacy/personal-data")]
    public Task<IActionResult> Personal([FromQuery] Guid requestId, [FromQuery] string? format,
        [FromServices] PersonalDataExportService personalExport) =>
        DownloadAsync(requestId, "personal", format, (user, _) => personalExport.ExportAsync(user));
}
