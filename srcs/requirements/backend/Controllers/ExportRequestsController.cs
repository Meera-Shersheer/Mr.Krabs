using System.Data.Common;
using System.Net.Mail;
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
    IEmailSender emailSender,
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

        return await CreateRequestAsync(user, input.Purpose, input.Format, input.Purpose == "financial" ? ids[0] : null);
    }

    private async Task<IActionResult> CreateRequestAsync(ApplicationUser user, string purpose, string format, int? workspaceId = null)
    {
        var deletion = purpose == ExportRequest.DeletionPurpose;
        var request = new ExportRequest
        {
            Id = Guid.NewGuid(), UserId = user.Id, Purpose = purpose, Format = format,
            WorkspaceId = workspaceId, SubmittedAt = DateTime.UtcNow
        };
        // Save the requester's own notice with the request.
        var actorNotification = new Notification
        {
            RecipientUserId = user.Id,
            ActorUserId = user.Id,
            Msg = deletion ? "You submitted an account deletion request." : "You submitted a data export request."
        };
        context.ExportRequests.Add(request);
        context.Notifications.Add(actorNotification);
        try
        {
            await context.SaveChangesAsync();
        }
        catch (DbUpdateException ex) when (ex.GetBaseException() is Microsoft.Data.SqlClient.SqlException { Number: 2601 or 2627 })
        {
            return Conflict(deletion ? "An account deletion request is already pending." : "An equivalent export request is already pending.");
        }

        // Refresh only after the request and notice are saved.
        await NotifyAsync(hub.Clients.User(user.Id), "NotificationsUpdated");
        await NotifyAdminsAsync();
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
        // Save the decision before attempting email delivery.
        var changed = await eligible.ExecuteUpdateAsync(update => update
            .SetProperty(row => row.Status, newStatus)
            .SetProperty(row => row.DecidedAt, now)
            .SetProperty(row => row.ExpiresAt, expiry));
        if (changed == 0)
            return Conflict("The request has already been decided or is no longer eligible.");

        await NotifyAsync(hub.Clients.User(request.UserId), "ExportRequestsChanged");
        await NotifyAdminsAsync();
        var sent = await SendDecisionEmailAsync(request, newStatus);
        return Ok(new { id, status = newStatus, expiresAt = expiry, confirmationEmail = sent ? "sent" : "unavailable" });
    }

    private async Task<bool> SendDecisionEmailAsync(ExportRequest request, string status)
    {
        var deletion = request.Purpose == ExportRequest.DeletionPurpose;
        var requestType = deletion ? "account deletion" : "export";
        try
        {
            var address = await context.Users.AsNoTracking().Where(user => user.Id == request.UserId)
                .Select(user => user.Email).SingleOrDefaultAsync();
            if (string.IsNullOrWhiteSpace(address))
            {
                logger.LogWarning("An {RequestType} decision email could not be sent because the requester has no email address.", requestType);
                return false;
            }

            if (deletion)
            {
                var nextStep = status == "approved"
                    ? "Sign in and confirm with your current password within 24 hours to delete your account."
                    : "Sign in to see its status.";
                await emailSender.SendEmailAsync(address, "Your account deletion request",
                    $"Your account deletion request was {status}. {nextStep}");
            }
            else
            {
                await emailSender.SendEmailAsync(address, "Your export request",
                    $"Your {request.Purpose} export request was {status}. Sign in to see its status.");
            }
            return true;
        }
        catch (Exception error) when (error is SmtpException or InvalidOperationException or FormatException or ArgumentException or DbException)
        {
            logger.LogWarning("An {RequestType} decision email could not be sent ({ErrorType}).", requestType, error.GetType().Name);
            return false;
        }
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

    private async Task NotifyAdminsAsync()
    {
        var administrators = await users.GetUsersInRoleAsync(AdminRole);
        if (administrators.Count > 0)
            await NotifyAsync(hub.Clients.Users(administrators.Select(admin => admin.Id)), "ComplianceQueueChanged");
    }

    private async Task NotifyAsync(IClientProxy clients, string eventName)
    {
        try
        {
            await clients.SendAsync(eventName);
        }
        catch (Exception)
        {
            logger.LogWarning("An export request changed but its refresh notification could not be sent.");
        }
    }
}
