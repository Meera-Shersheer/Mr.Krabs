using backend.Data;
using backend.Hubs;
using backend.Models;
using backend.Privacy;
using backend.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;

namespace backend.Controllers;

[Authorize]
[ApiController]
public sealed partial class ExportRequestsController(
    AppDbContext context,
    UserManager<ApplicationUser> users,
    ExportService financialExport,
    IHubContext<FinancialTrackerHub> hub,
    ILogger<ExportRequestsController> logger) : ControllerBase
{
    private const string AdminRole = "Admin";

    public sealed record SubmitRequest(string Purpose, string Format, int? WorkspaceId,
        DateOnly? StartDate, DateOnly? EndDate, int? CategoryId);

    [HttpPost("api/privacy/export-requests")]
    [RequestSizeLimit(4096)]
    public async Task<IActionResult> Submit(SubmitRequest input)
    {
        var user = await users.GetUserAsync(User);
        if (user is null)
            return Unauthorized();
        if ((input.Purpose, input.Format) is not (("financial", "json") or ("financial", "csv") or ("personal", "json")))
            return BadRequest("Select a JSON or CSV financial export or a JSON personal data report.");
        if (input.WorkspaceId is not null || input.StartDate is not null || input.EndDate is not null || input.CategoryId is not null)
            return BadRequest("A financial export covers your personal workspace.");

        if (await users.IsInRoleAsync(user, AdminRole))
            return StatusCode(StatusCodes.Status403Forbidden);

        var ids = await PersonalExportWorkspace.FindOwnedIdsAsync(context, user.Id);
        if (input.Purpose == "financial" &&
            (ids.Count != 1 || await PersonalExportWorkspace.HasOtherUsersDataAsync(context, ids[0], user.Id)))
            return Conflict("An exclusively owned personal workspace is required.");

        // Save the request with the workspace the user owns now.
        var request = new ExportRequest
        {
            Id = Guid.NewGuid(), UserId = user.Id, Purpose = input.Purpose, Format = input.Format,
            WorkspaceId = input.Purpose == "financial" ? ids[0] : null, SubmittedAt = DateTime.UtcNow
        };
        context.ExportRequests.Add(request);
        // Save the requester's own notice with the request.
        context.Notifications.Add(new Notification
        {
            RecipientUserId = user.Id,
            ActorUserId = user.Id,
            Msg = "You submitted a data export request."
        });
        try
        {
            await context.SaveChangesAsync();
        }
        catch (DbUpdateException ex) when (ex.GetBaseException() is Microsoft.Data.SqlClient.SqlException { Number: 2601 or 2627 })
        {
            return Conflict("An equivalent export request is already pending.");
        }

        // Refresh only after the request and notice are saved.
        await NotifyAsync([user.Id], "NotificationsUpdated");
        var administrators = await users.GetUsersInRoleAsync(AdminRole);
        await NotifyAsync(administrators.Select(admin => admin.Id).ToArray(), "ComplianceQueueChanged");
        return StatusCode(StatusCodes.Status201Created, new { request.Id, request.Status });
    }

    [HttpGet("api/privacy/export-requests")]
    public async Task<IActionResult> Mine([FromQuery] int page = 1)
    {
        var user = await users.GetUserAsync(User);
        if (user is null)
            return Unauthorized();
        return await ListAsync(context.ExportRequests.Where(request => request.UserId == user.Id), page, false);
    }

    [HttpGet("api/admin/compliance/export-requests")]
    public async Task<IActionResult> Queue([FromQuery] int page = 1, [FromQuery] string? status = null)
    {
        var user = await users.GetUserAsync(User);
        if (user is null)
            return Unauthorized();
        if (!await users.IsInRoleAsync(user, AdminRole))
            return StatusCode(StatusCodes.Status403Forbidden);
        return await ListAsync(context.ExportRequests.Where(row => status == null || row.Status == status), page, true);
    }

    [HttpPost("api/admin/compliance/export-requests/{id:guid}/{decision}")]
    public async Task<IActionResult> Decide(Guid id, string decision)
    {
        var admin = await users.GetUserAsync(User);
        if (admin is null)
            return Unauthorized();
        // Read current Identity membership so a removed role cannot approve with an old token.
        if (!await users.IsInRoleAsync(admin, AdminRole))
            return StatusCode(StatusCodes.Status403Forbidden);
        if (decision is not ("approve" or "reject" or "revoke"))
            return BadRequest("Use approve, reject, or revoke.");

        var request = await context.ExportRequests.AsNoTracking().SingleOrDefaultAsync(row => row.Id == id);
        if (request is null)
            return NotFound();
        if (request.UserId == admin.Id)
            return StatusCode(StatusCodes.Status403Forbidden);

        var now = DateTime.UtcNow;
        var newStatus = decision switch { "approve" => "approved", "reject" => "rejected", _ => "revoked" };
        DateTime? expiry = decision == "approve" ? now.AddHours(24) : null;
        var eligible = context.ExportRequests.Where(row => row.Id == id &&
            (decision == "revoke"
                ? row.Status == "approved" && row.DownloadedAt == null && row.ExpiresAt > now
                : row.Status == "pending"));
        // Commit the decision and its email together so a restart cannot lose notification delivery.
        await using var transaction = await context.Database.BeginTransactionAsync();
        var changed = await eligible.ExecuteUpdateAsync(update => update
            .SetProperty(row => row.Status, newStatus)
            .SetProperty(row => row.DecidedAt, now)
            .SetProperty(row => row.ExpiresAt, expiry));
        if (changed == 0)
            return Conflict("The request has already been decided or is no longer eligible.");

        context.ExportDecisionEmails.Add(new ExportDecisionEmail
        {
            RequestId = id, Decision = newStatus, NextAttemptAt = now
        });
        await context.SaveChangesAsync();
        await transaction.CommitAsync();

        await NotifyAsync([request.UserId], "ExportRequestsChanged");
        var administrators = await users.GetUsersInRoleAsync(AdminRole);
        await NotifyAsync(administrators.Select(user => user.Id).ToArray(), "ComplianceQueueChanged");
        return Ok(new { id, status = newStatus, expiresAt = expiry, confirmationEmail = "queued" });
    }

    [HttpGet("api/privacy/export")]
    public Task<IActionResult> Financial([FromQuery] Guid requestId, [FromQuery] string? format) =>
        DownloadAsync(requestId, "financial", format,
            (user, request) => financialExport.ExportAsync(user, request.WorkspaceId!.Value, request.Format == "csv"));

    private async Task<IActionResult> DownloadAsync(Guid id, string purpose, string? format,
        Func<ApplicationUser, ExportRequest, Task<PrivacyResult>> generate)
    {
        Response.Headers["Cache-Control"] = "no-store";
        var user = await users.GetUserAsync(User);
        if (user is null)
            return Unauthorized();
        if (await users.IsInRoleAsync(user, AdminRole))
            return StatusCode(StatusCodes.Status403Forbidden);
        if (id == Guid.Empty)
            return StatusCode(StatusCodes.Status403Forbidden, "An approved export request is required.");

        var requests = context.ExportRequests.Where(row => row.Id == id && row.UserId == user.Id && row.Purpose == purpose);
        var request = await requests.AsNoTracking().SingleOrDefaultAsync();
        if (request is null)
            return NotFound();
        // Check that the approval is active and has not been used.
        if (request.Status != "approved" || request.DownloadedAt is not null || request.ExpiresAt is null || request.ExpiresAt <= DateTime.UtcNow)
            return StatusCode(StatusCodes.Status403Forbidden, "This export request cannot be used to download a report.");
        if (format is not null && format != request.Format)
            return BadRequest("The download format must match the approved request.");

        var csv = request.Format == "csv";
        var result = await generate(user, request);
        if (result.Outcome != PrivacyOutcome.Success)
            return result.Outcome == PrivacyOutcome.NotFound ? NotFound(result.Value) : Conflict(result.Value);

        // Claim the download only after successful generation. Revocation and competing downloads use the same row.
        var now = DateTime.UtcNow;
        var consumed = await requests.Where(row => row.Status == "approved" &&
                row.DownloadedAt == null && row.ExpiresAt > now)
            .ExecuteUpdateAsync(update => update.SetProperty(row => row.DownloadedAt, now));
        if (consumed == 0)
            return StatusCode(StatusCodes.Status403Forbidden, "This export request is no longer available.");

        var fileName = purpose == "personal" ? "my-personal-data.json"
            : csv ? "my-financial-data.csv" : "my-financial-data.json";
        return File((byte[])result.Value!, csv ? "text/csv; charset=utf-8" : "application/json", fileName);
    }

    private async Task<IActionResult> ListAsync(IQueryable<ExportRequest> rows, int page, bool admin)
    {
        if (page is < 1 or > 100000)
            return BadRequest("Use a page between 1 and 100000.");
        Response.Headers["Cache-Control"] = "no-store";
        var result = await rows.OrderByDescending(row => row.SubmittedAt).ThenBy(row => row.Id)
            .Skip((page - 1) * 50).Take(50)
            .Select(row => new
            {
                row.Id, RequesterId = admin ? row.UserId : null, row.Purpose, row.Format, row.Status,
                row.WorkspaceId, row.StartDate, row.EndDate, row.CategoryId,
                row.SubmittedAt, row.DecidedAt, row.ExpiresAt, row.DownloadedAt
            }).ToListAsync();
        return Ok(result.Select(row => new
        {
            row.Id, row.RequesterId, row.Purpose, row.Format, row.Status, row.WorkspaceId,
            row.StartDate, row.EndDate, row.CategoryId,
            SubmittedAt = DateTime.SpecifyKind(row.SubmittedAt, DateTimeKind.Utc),
            DecidedAt = AsUtc(row.DecidedAt),
            ExpiresAt = AsUtc(row.ExpiresAt),
            DownloadedAt = AsUtc(row.DownloadedAt)
        }));
    }

    private static DateTime? AsUtc(DateTime? value) =>
        value is { } date ? DateTime.SpecifyKind(date, DateTimeKind.Utc) : null;

    private async Task NotifyAsync(IReadOnlyList<string> recipients, string eventName)
    {
        if (recipients.Count == 0)
            return;
        try
        {
            await hub.Clients.Users(recipients).SendAsync(eventName);
        }
        catch (Exception)
        {
            logger.LogWarning("An export request changed but its refresh notification could not be sent.");
        }
    }
}
