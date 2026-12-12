using System.Data;
using System.Net.Mail;
using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using backend.Data;
using backend.Dtos;
using backend.Services;
using backend.Hubs;
using backend.Models;

namespace backend.Controllers;

[Authorize(Policy = ActiveAdminRequirement.PolicyName)]
[Route("api/admin/broadcasts")]
[ApiController]
public class AdminBroadcastsController : ControllerBase
{
    private readonly AppDbContext _context;
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly IHubContext<FinancialTrackerHub> _hubContext;

    private readonly IEmailSender _emailSender;

    public AdminBroadcastsController(AppDbContext context, UserManager<ApplicationUser> userManager,
        IHubContext<FinancialTrackerHub> hubContext, IEmailSender emailSender)
    {
        _context = context;
        _userManager = userManager;
        _hubContext = hubContext;
        _emailSender = emailSender;
    }

    [HttpPost]
    [ProducesResponseType<AdminBroadcastResultDto>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<AdminBroadcastResultDto>> Send(
        [FromBody] AdminBroadcastDto request, [FromServices] WorkspaceOwnershipSettings ownershipSettings, CancellationToken cancellationToken)
    {
        var currentUser = await _userManager.GetUserAsync(User);
        if (currentUser is null)
            return Unauthorized();

        try
        {
            await using var transaction = await _context.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);
            if (!await AdminAccountQueries.SelectActiveAdminUserIds(_context)
                .AnyAsync(userId => userId == currentUser.Id, cancellationToken))
                return Forbid();

            var audience = request.Audience.Trim().ToUpperInvariant();
            var selectedIds = request.UserIds ?? [];
            if (audience is not ("ALL" or "SELECTED" or "WORKSPACEOWNERS" or "INACTIVE") ||
                (audience != "SELECTED" && selectedIds.Count != 0) ||
                (audience == "SELECTED" && (selectedIds.Count == 0 || selectedIds.Any(string.IsNullOrWhiteSpace))))
                return BadRequest("Use All, Inactive or WorkspaceOwners without user IDs, or Selected with one or more user IDs.");

            var type = request.Type.Trim().ToUpperInvariant() switch
            {
                "INFO" => "Info",
                "WARNING" => "Warning",
                "MAINTENANCE" => "Maintenance",
                _ => null
            };
            if (type is null)
                return BadRequest("Use type=Info, Warning, or Maintenance.");

            var actionUrl = request.ActionUrl?.Trim();
            if (!string.IsNullOrEmpty(actionUrl) && (!Uri.TryCreate(actionUrl, UriKind.Absolute, out var uri) ||
                (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps)))
                return BadRequest("Action URL must be an absolute HTTP or HTTPS URL.");

            var activeUsers = _context.Users.AsNoTracking()
                .Where(user => user.LockoutEnd != AdminAccountQueries.AdministrativeLockoutEnd);
            var selected = selectedIds.Select(id => id!.Trim()).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
            if (audience == "SELECTED")
                activeUsers = activeUsers.Where(user => selected.Contains(user.Id));

            if (audience == "WORKSPACEOWNERS")
                activeUsers = activeUsers.Where(user => user.WorkspaceMemberships.Any(member =>
                    member.Role == WorkspaceRole.Owner && member.Workspace.Type == WorkspaceType.Organization));

            if (audience == "INACTIVE")
            {
                var policy = await ownershipSettings.ReadAsync(cancellationToken);
                var now = DateTime.UtcNow;
                var cutoff = now.AddDays(-Math.Min(policy.InactivityDays, (int)(now - DateTime.MinValue).TotalDays));
                activeUsers = activeUsers.Where(user => (user.LastActiveAt ?? user.CreatedAt) < cutoff);
            }

            var recipients = await activeUsers.Select(user => new { user.Id, user.Email, user.EmailConfirmed })
                .ToListAsync(cancellationToken);
            if (audience == "SELECTED" && recipients.Count != selected.Length)
                return BadRequest("Every selected user must exist and have an active account.");

            // Existing notifications have one text field, including for optional links.
            var message = $"[{type}] {request.Title.Trim()}\n{request.Message.Trim()}";
            if (!string.IsNullOrEmpty(actionUrl))
                message += $"\n{actionUrl}";

            _context.Notifications.AddRange(recipients.Select(user => new Notification
            {
                RecipientUserId = user.Id,
                ActorUserId = currentUser.Id,
                Msg = message
            }));

            await _context.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            await _hubContext.SendNotificationsUpdatedToUsersAsync(recipients.Select(user => user.Id));
            var emailsSent = 0;
            var emailsFailed = 0;
            var emailsSkipped = 0;
            if (request.SendEmail)
            {
                var html = "<p>" + HtmlEncoder.Default.Encode(message).Replace("\n", "<br>") + "</p>";
                foreach (var user in recipients)
                {
                    if (!user.EmailConfirmed || string.IsNullOrWhiteSpace(user.Email))
                    {
                        emailsSkipped++;
                        continue;
                    }

                    try
                    {
                        await _emailSender.SendEmailAsync(user.Email, "Financial Tracker announcement", html);
                        emailsSent++;
                    }
                    catch (Exception error) when (error is SmtpException or InvalidOperationException or ArgumentException or FormatException)
                    {
                        emailsFailed++;
                    }
                }
            }
            return Ok(new AdminBroadcastResultDto(recipients.Count, emailsSent, emailsFailed, emailsSkipped));
        }
        catch (Exception exception) when (exception.GetBaseException() is SqlException { Number: 1205 })
        {
            return Conflict("The audience changed during the broadcast. Reload and try again.");
        }
    }
}
