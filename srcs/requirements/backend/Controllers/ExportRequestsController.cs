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
public sealed partial class ExportRequestsController : ControllerBase
{
    private const string AdminRole = "Admin";

    private readonly AppDbContext _context;
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly ExportService _financialExport;
    private readonly IEmailSender _emailSender;
    private readonly IHubContext<FinancialTrackerHub> _hub;
    private readonly ILogger<ExportRequestsController> _logger;

    public ExportRequestsController(
        AppDbContext context,
        UserManager<ApplicationUser> users,
        ExportService financialExport,
        IEmailSender emailSender,
        IHubContext<FinancialTrackerHub> hub,
        ILogger<ExportRequestsController> logger)
    {
        _context = context;
        _userManager = users;
        _financialExport = financialExport;
        _emailSender = emailSender;
        _hub = hub;
        _logger = logger;
    }

    public sealed record SubmitRequest(string Purpose, string Format, int? WorkspaceId,
        DateOnly? StartDate, DateOnly? EndDate, int? CategoryId);

    [HttpPost("api/privacy/export-requests")]
    [RequestSizeLimit(4096)]
    public async Task<IActionResult> Submit(SubmitRequest input)
    {
        var user = await _userManager.GetUserAsync(User);
        if (user is null)
            return Unauthorized();
        bool isFinancialExport = input.Purpose == "financial" && (input.Format == "json" || input.Format == "csv");
        bool isPersonalReport = input.Purpose == "personal" && input.Format == "json";
        if (!isFinancialExport && !isPersonalReport)
            return BadRequest("Select a JSON or CSV financial export or a JSON personal data report.");
        if (input.WorkspaceId is not null || input.StartDate is not null ||
            input.EndDate is not null || input.CategoryId is not null)
            return BadRequest("A financial export covers your personal workspace.");

        if (await _userManager.IsInRoleAsync(user, AdminRole))
            return StatusCode(StatusCodes.Status403Forbidden);

        int? workspaceId = null;
        if (isFinancialExport)
        {
            var ownedWorkspaceIds = await PersonalExportWorkspace.FindOwnedIdsAsync(_context, user.Id);
            if (ownedWorkspaceIds.Count != 1 ||
                await PersonalExportWorkspace.HasOtherUsersDataAsync(_context, ownedWorkspaceIds[0], user.Id))
                return Conflict("An exclusively owned personal workspace is required.");

            workspaceId = ownedWorkspaceIds[0];
        }

        return await SaveRequestAsync(user, input.Purpose, input.Format, workspaceId);
    }

    private async Task<IActionResult> SaveRequestAsync(ApplicationUser user, string purpose, string format, int? workspaceId = null)
    {
        var isDeletionRequest = purpose == ExportRequest.DeletionPurpose;
        var request = new ExportRequest
        {
            Id = Guid.NewGuid(),
            UserId = user.Id,
            Purpose = purpose,
            Format = format,
            WorkspaceId = workspaceId,
            SubmittedAt = DateTime.UtcNow
        };
        // Save the notice with the request. A self-owned notice adds no link to another account.
        var submissionNotice = new Notification
        {
            RecipientUserId = user.Id,
            ActorUserId = user.Id,
            Msg = isDeletionRequest ? "You submitted an account deletion request." : "You submitted a data export request."
        };
        _context.ExportRequests.Add(request);
        _context.Notifications.Add(submissionNotice);
        try
        {
            // The database also rejects duplicate pending requests submitted at the same time.
            await _context.SaveChangesAsync();
        }
        catch (DbUpdateException ex) when (ex.GetBaseException() is Microsoft.Data.SqlClient.SqlException { Number: 2601 or 2627 })
        {
            return Conflict(isDeletionRequest ? "An account deletion request is already pending." : "An equivalent export request is already pending.");
        }

        // Refresh only after the request and notice are saved.
        await NotifyAsync(_hub.Clients.User(user.Id), "NotificationsUpdated");
        await NotifyAdminsAsync();
        return StatusCode(StatusCodes.Status201Created, new { request.Id, request.Status });
    }

    [HttpGet("api/privacy/export-requests")]
    public async Task<IActionResult> Mine([FromQuery] int page = 1)
    {
        var user = await _userManager.GetUserAsync(User);
        if (user is null)
            return Unauthorized();
        var ownRequests = _context.ExportRequests.Where(request => request.UserId == user.Id);
        return await ListRequestsAsync(ownRequests, page, includeRequesterId: false);
    }

    [HttpGet("api/admin/compliance/export-requests")]
    public async Task<IActionResult> Queue([FromQuery] int page = 1, [FromQuery] string? status = null)
    {
        var user = await _userManager.GetUserAsync(User);
        if (user is null)
            return Unauthorized();
        if (!await _userManager.IsInRoleAsync(user, AdminRole))
            return StatusCode(StatusCodes.Status403Forbidden);
        var queue = _context.ExportRequests.Where(request => status == null || request.Status == status);
        return await ListRequestsAsync(queue, page, includeRequesterId: true);
    }

    [HttpPost("api/admin/compliance/export-requests/{id:guid}/{decision}")]
    public async Task<IActionResult> Decide(Guid id, string decision)
    {
        var admin = await _userManager.GetUserAsync(User);
        if (admin is null)
            return Unauthorized();
        // Read current Identity membership so a removed role cannot approve with an old token.
        if (!await _userManager.IsInRoleAsync(admin, AdminRole))
            return StatusCode(StatusCodes.Status403Forbidden);
        if (decision is not ("approve" or "reject" or "revoke"))
            return BadRequest("Use approve, reject, or revoke.");

        var request = await _context.ExportRequests
            .AsNoTracking()
            .SingleOrDefaultAsync(row => row.Id == id);
        if (request is null)
            return NotFound();
        if (request.UserId == admin.Id)
            return StatusCode(StatusCodes.Status403Forbidden);

        var decidedAt = DateTime.UtcNow;
        var newStatus = decision switch
        {
            "approve" => "approved",
            "reject" => "rejected",
            _ => "revoked"
        };
        DateTime? expiresAt = decision == "approve" ? decidedAt.AddHours(24) : null;
        var eligibleRequests = _context.ExportRequests.Where(row => row.Id == id);
        if (decision == "revoke")
        {
            eligibleRequests = eligibleRequests.Where(row => row.Status == "approved" &&
                row.DownloadedAt == null && row.ExpiresAt > decidedAt);
        }
        else
        {
            eligibleRequests = eligibleRequests.Where(row => row.Status == "pending");
        }

        // Check eligibility in the update itself so concurrent decisions cannot both succeed.
        var updatedRequests = await eligibleRequests.ExecuteUpdateAsync(update => update
            .SetProperty(row => row.Status, newStatus)
            .SetProperty(row => row.DecidedAt, decidedAt)
            .SetProperty(row => row.ExpiresAt, expiresAt));
        if (updatedRequests == 0)
            return Conflict("The request has already been decided or is no longer eligible.");

        await NotifyAsync(_hub.Clients.User(request.UserId), "ExportRequestsChanged");
        await NotifyAdminsAsync();
        var emailSent = await SendDecisionEmailAsync(request, newStatus);
        return Ok(new { id, status = newStatus, expiresAt, confirmationEmail = emailSent ? "sent" : "unavailable" });
    }

    private async Task<bool> SendDecisionEmailAsync(ExportRequest request, string status)
    {
        var isDeletionRequest = request.Purpose == ExportRequest.DeletionPurpose;
        var requestType = isDeletionRequest ? "account deletion" : "export";
        try
        {
            var requesterEmail = await _context.Users
                .AsNoTracking()
                .Where(user => user.Id == request.UserId)
                .Select(user => user.Email)
                .SingleOrDefaultAsync();
            if (string.IsNullOrWhiteSpace(requesterEmail))
            {
                _logger.LogWarning("An {RequestType} decision email could not be sent because the requester has no email address.", requestType);
                return false;
            }

            if (isDeletionRequest)
            {
                var nextStep = status == "approved"
                    ? "Sign in and confirm with your current password within 24 hours to delete your account."
                    : "Sign in to see its status.";
                await _emailSender.SendEmailAsync(requesterEmail, "Your account deletion request",
                    $"Your account deletion request was {status}. {nextStep}");
            }
            else
            {
                await _emailSender.SendEmailAsync(requesterEmail, "Your export request",
                    $"Your {request.Purpose} export request was {status}. Sign in to see its status.");
            }
            return true;
        }
        catch (Exception error) when (error is SmtpException or InvalidOperationException or FormatException or ArgumentException or DbException)
        {
            _logger.LogWarning("An {RequestType} decision email could not be sent ({ErrorType}).", requestType, error.GetType().Name);
            return false;
        }
    }

    [HttpGet("api/privacy/export")]
    public Task<IActionResult> Financial([FromQuery] Guid requestId, [FromQuery] string? format) =>
        DownloadApprovedReportAsync(requestId, "financial", format,
            (user, request) => request.WorkspaceId is int workspaceId
                ? _financialExport.ExportAsync(user, workspaceId, request.Format == "csv")
                : Task.FromResult(PrivacyResult.Conflict("This approval is missing its workspace. Submit a new financial export request.")));

    private async Task<IActionResult> DownloadApprovedReportAsync(
        Guid requestId, string purpose, string? format,
        Func<ApplicationUser, ExportRequest, Task<PrivacyResult>> generateReport)
    {
        Response.Headers["Cache-Control"] = "no-store";
        var user = await _userManager.GetUserAsync(User);
        if (user is null)
            return Unauthorized();
        if (await _userManager.IsInRoleAsync(user, AdminRole))
            return StatusCode(StatusCodes.Status403Forbidden);
        if (requestId == Guid.Empty)
            return StatusCode(StatusCodes.Status403Forbidden, "An approved export request is required.");

        // Match both the owner and the report type before disclosing whether the request exists.
        var matchingRequests = _context.ExportRequests.Where(row =>
            row.Id == requestId && row.UserId == user.Id && row.Purpose == purpose);
        var request = await matchingRequests.AsNoTracking().SingleOrDefaultAsync();
        if (request is null)
            return NotFound();
        if (request.Status != "approved" || request.DownloadedAt is not null ||
            request.ExpiresAt is null || request.ExpiresAt <= DateTime.UtcNow)
            return StatusCode(StatusCodes.Status403Forbidden, "This export request cannot be used to download a report.");
        if (format is not null && format != request.Format)
            return BadRequest("The download format must match the approved request.");

        bool isCsv = request.Format == "csv";
        var reportResult = await generateReport(user, request);
        if (reportResult.Outcome == PrivacyOutcome.NotFound)
            return NotFound(reportResult.Value);
        if (reportResult.Outcome != PrivacyOutcome.Success)
            return Conflict(reportResult.Value);

        // Claim the approval only after generating the file. Recheck it in case another request used or revoked it.
        var downloadedAt = DateTime.UtcNow;
        var claimedRequests = await matchingRequests
            .Where(row => row.Status == "approved" && row.DownloadedAt == null && row.ExpiresAt > downloadedAt)
            .ExecuteUpdateAsync(update => update.SetProperty(row => row.DownloadedAt, downloadedAt));
        if (claimedRequests == 0)
            return StatusCode(StatusCodes.Status403Forbidden, "This export request is no longer available.");

        var fileName = isCsv ? "my-financial-data.csv" : "my-financial-data.json";
        if (purpose == "personal")
            fileName = "my-personal-data.json";

        var contentType = isCsv ? "text/csv; charset=utf-8" : "application/json";
        return File((byte[])reportResult.Value!, contentType, fileName);
    }

    private async Task<IActionResult> ListRequestsAsync(IQueryable<ExportRequest> requests, int page, bool includeRequesterId)
    {
        if (page is < 1 or > 100000)
            return BadRequest("Use a page between 1 and 100000.");
        Response.Headers["Cache-Control"] = "no-store";
        var pageOfRequests = await requests
            .OrderByDescending(row => row.SubmittedAt)
            .ThenBy(row => row.Id)
            .Skip((page - 1) * 50)
            .Take(50)
            .Select(row => new
            {
                row.Id,
                RequesterId = includeRequesterId ? row.UserId : null,
                row.Purpose,
                row.Format,
                row.Status,
                row.WorkspaceId,
                row.StartDate,
                row.EndDate,
                row.CategoryId,
                row.SubmittedAt,
                row.DecidedAt,
                row.ExpiresAt,
                row.DownloadedAt
            })
            .ToListAsync();

        // SQL Server returns these timestamps without a time zone. Label them as UTC before sending them.
        return Ok(pageOfRequests.Select(row => new
        {
            row.Id,
            row.RequesterId,
            row.Purpose,
            row.Format,
            row.Status,
            row.WorkspaceId,
            row.StartDate,
            row.EndDate,
            row.CategoryId,
            SubmittedAt = DateTime.SpecifyKind(row.SubmittedAt, DateTimeKind.Utc),
            DecidedAt = AsUtc(row.DecidedAt),
            ExpiresAt = AsUtc(row.ExpiresAt),
            DownloadedAt = AsUtc(row.DownloadedAt)
        }));
    }

    private static DateTime? AsUtc(DateTime? value) =>
        value.HasValue ? DateTime.SpecifyKind(value.Value, DateTimeKind.Utc) : null;

    private async Task NotifyAdminsAsync()
    {
        var administrators = await _userManager.GetUsersInRoleAsync(AdminRole);
        if (administrators.Count > 0)
            await NotifyAsync(_hub.Clients.Users(administrators.Select(admin => admin.Id)), "ComplianceQueueChanged");
    }

    private async Task NotifyAsync(IClientProxy clients, string eventName)
    {
        try
        {
            await clients.SendAsync(eventName);
        }
        catch (Exception)
        {
            _logger.LogWarning("An export request changed but its refresh notification could not be sent.");
        }
    }
}
