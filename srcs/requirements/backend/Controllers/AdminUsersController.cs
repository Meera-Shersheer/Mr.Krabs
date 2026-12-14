using System.Data;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using backend.Data;
using backend.Dtos;
using backend.Hubs;
using backend.Models;
using backend.Privacy;
using backend.Services;
using static backend.Data.AdminAccountQueries;

namespace backend.Controllers;

[Authorize(Policy = ActiveAdminRequirement.PolicyName)]
[Route("api/admin/users")]
[ApiController]
public class AdminUsersController : ControllerBase
{
    private const string AdminRole = "Admin";

    private readonly AppDbContext _context;
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly AccountEmailService _accountEmail;
    private readonly ConnectionTracker _connections;
    private readonly AutomaticWorkspaceOwnership _automaticOwnership;
    private readonly IHubContext<FinancialTrackerHub> _hubContext;
    private readonly AccountDeletionService _accountDeletionService;

    public AdminUsersController(AppDbContext context, UserManager<ApplicationUser> userManager,
        AccountEmailService accountEmail, ConnectionTracker connections, AutomaticWorkspaceOwnership automaticOwnership,
        IHubContext<FinancialTrackerHub> hubContext, AccountDeletionService accountDeletionService)
    {
        _context = context;
        _userManager = userManager;
        _accountEmail = accountEmail;
        _connections = connections;
        _automaticOwnership = automaticOwnership;
        _hubContext = hubContext;
        _accountDeletionService = accountDeletionService;
    }

    [HttpGet]
    [ProducesResponseType<List<AdminUserDto>>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<List<AdminUserDto>>> GetAllUsers(
        CancellationToken cancellationToken, [FromQuery] string? search, [FromQuery] string? role)
    {
        var requestedRole = role?.Trim().ToUpperInvariant();
        if (requestedRole is not (null or "" or "ADMIN" or "USER"))
            return BadRequest("Use role=Admin or role=User.");

        var users = _context.Users.AsNoTracking();
        var searchTerm = search?.Trim();
        if (!string.IsNullOrEmpty(searchTerm))
        {
            var normalizedSearch = searchTerm.ToUpperInvariant();
            users = users.Where(user => user.Id == searchTerm ||
                user.FullName.ToUpper().Contains(normalizedSearch) ||
                (user.Email != null && user.Email.ToUpper().Contains(normalizedSearch)));
        }

        var results = await SelectUsers(users, requestedRole).ToListAsync(cancellationToken);
        Response.Headers.CacheControl = "no-store";
        return Ok(results);
    }

    [HttpDelete("{id}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> DeleteUser(string id)
    {
        Response.Headers.CacheControl = "no-store";
        var admin = await _userManager.GetUserAsync(User);
        if (admin is null)
            return Unauthorized();

        var user = await _userManager.FindByIdAsync(id);
        if (user is null)
            return NotFound("User not found.");

        var deletionResult = await _accountDeletionService.DeleteByAdminAsync(user, admin.Id);
        return deletionResult.Outcome switch
        {
            PrivacyOutcome.Success => NoContent(),
            PrivacyOutcome.Forbidden => StatusCode(StatusCodes.Status403Forbidden, deletionResult.Value),
            PrivacyOutcome.NotFound => NotFound(deletionResult.Value),
            PrivacyOutcome.Conflict => Conflict(deletionResult.Value),
            _ => Problem(statusCode: StatusCodes.Status500InternalServerError,
                title: "The user account could not be deleted.")
        };
    }

    [HttpPost]
    [ProducesResponseType<AdminCreateUserResponseDto>(StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<AdminCreateUserResponseDto>> CreateUser(
        [FromBody] AdminCreateUserDto request, CancellationToken cancellationToken)
    {
        var role = request.Role.Trim().ToUpperInvariant() switch
        {
            "USER" => "User",
            "ADMIN" => AdminRole,

            _ => null
        };
        if (role is null)
            return BadRequest("Use role=Admin or role=User.");

        var email = request.Email.Trim();
        if (await _userManager.FindByEmailAsync(email) is not null)
            return Conflict("A user with this email already exists.");

        var user = new ApplicationUser
        {
            FullName = request.FullName.Trim(),
            UserName = email,
            Email = email
        };

        // Save the account and its personal workspace together.
        await using var transaction = await _context.Database.BeginTransactionAsync(cancellationToken);
        IdentityResult result;
        try
        {
            result = await _userManager.CreateAsync(user);
        }
        catch (DbUpdateException exception) when (exception.InnerException is SqlException { Number: 2601 or 2627 })
        {
            return Conflict("A user with this email already exists.");
        }

        if (!result.Succeeded)
        {
            if (result.Errors.Any(error => error.Code is "DuplicateEmail" or "DuplicateUserName"))
                return Conflict("A user with this email already exists.");

            return BadRequest(result.Errors);
        }

        var roleResult = await _userManager.AddToRoleAsync(user, role);
        if (!roleResult.Succeeded)
            return BadRequest(roleResult.Errors);

        var personalWorkspace = new Workspace
        {
            Name = "My workspace",
            Type = WorkspaceType.Personal
        };
        _context.WorkspaceMembers.Add(new WorkspaceMember
        {
            UserId = user.Id,
            Workspace = personalWorkspace,
            Role = WorkspaceRole.Owner
        });

        await _context.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        await _hubContext.SendAdminDashboardChangedToAdminsAsync(_context, cancellationToken);

        Response.Headers.CacheControl = "no-store";
        var setupEmailSent = await _accountEmail.SendAccountSetupEmailAsync(user);
        return StatusCode(StatusCodes.Status201Created,
            new AdminCreateUserResponseDto(
                new AdminUserDto(
                    user.Id, user.FullName, user.Email, role, "Active",
                    user.CreatedAt, user.LastActiveAt,
                    WorkspaceCount: 1,
                    SharedGoalCount: 0,
                    EmailConfirmed: user.EmailConfirmed,
                    TwoFactorEnabled: user.TwoFactorEnabled),
                setupEmailSent));
    }

    [HttpPut("{id}")]
    [ProducesResponseType<AdminUserDto>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<AdminUserDto>> UpdateUser(
        string id, [FromBody] AdminUpdateUserDto request, CancellationToken cancellationToken)
    {
        var user = await _userManager.FindByIdAsync(id);
        if (user is null)
            return NotFound("User not found.");

        var email = request.Email.Trim();
        var emailChanged = !string.Equals(user.Email, email, StringComparison.OrdinalIgnoreCase);
        if (emailChanged && await IsBannedAsync(user))
            return Conflict("The email of a banned user cannot be changed.");

        var existingUser = await _userManager.FindByEmailAsync(email);
        if (existingUser is not null && existingUser.Id != user.Id)
            return Conflict("A user with this email already exists.");

        if (emailChanged)
        {
            user.EmailConfirmed = false;
            AccountSessions.Revoke(user);
        }

        user.FullName = request.FullName.Trim();
        user.Email = email;
        user.UserName = email;

        IdentityResult result;
        try
        {
            result = await _userManager.UpdateAsync(user);
        }
        catch (DbUpdateException exception) when (exception.InnerException is SqlException { Number: 2601 or 2627 })
        {
            return Conflict("A user with this email already exists.");
        }

        if (!result.Succeeded)
        {
            if (result.Errors.Any(error => error.Code is "DuplicateEmail" or "DuplicateUserName"))
                return Conflict("A user with this email already exists.");

            if (result.Errors.Any(error => error.Code == "ConcurrencyFailure"))
                return Conflict("The user was changed by another request. Reload and try again.");

            return BadRequest(result.Errors);
        }

        var updatedUser = await SelectUsers(_context.Users.AsNoTracking().Where(row => row.Id == user.Id))
            .SingleOrDefaultAsync(cancellationToken);
        if (updatedUser is null)
            return NotFound("User not found.");

        var currentUser = await _userManager.GetUserAsync(User);
        if (currentUser is null)
            return Unauthorized();

        _context.Notifications.Add(new Notification
        {
            RecipientUserId = user.Id,
            ActorUserId = currentUser.Id,
            Msg = "Your account details were updated by an administrator."
        });
        await _context.SaveChangesAsync(cancellationToken);
        await _hubContext.SendNotificationsUpdatedToUsersAsync([user.Id]);

        Response.Headers.CacheControl = "no-store";
        if (emailChanged)
        {
            _connections.AbortConnections(user.Id);
            Response.Headers["X-Account-Email"] = await _accountEmail.SendConfirmationEmailAsync(user) ? "sent" : "unavailable";
        }

        return Ok(updatedUser);
    }

    // [HttpPut("{id}/role")]
    // [ProducesResponseType(StatusCodes.Status204NoContent)]
    // [ProducesResponseType(StatusCodes.Status400BadRequest)]
    // [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    // [ProducesResponseType(StatusCodes.Status403Forbidden)]
    // [ProducesResponseType(StatusCodes.Status404NotFound)]
    // [ProducesResponseType(StatusCodes.Status409Conflict)]
    // public async Task<IActionResult> UpdateUserRole(
    //     string id, [FromBody] AdminUpdateUserRoleDto request, CancellationToken cancellationToken)
    // {
    //     var currentUser = await _userManager.GetUserAsync(User);
    //     if (currentUser is null)
    //         return Unauthorized();

    //     var requestedRole = request.Role.Trim().ToUpperInvariant();

    //     try
    //     {
    //         // Keep the permission check, last-admin count, and role write in the same transaction.
    //         await using var transaction = await _context.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);
    //         var adminUserIds = SelectAdminUserIds(_context);
    //         var activeAdminUserIds = SelectActiveAdminUserIds(_context);
    //         if (!await activeAdminUserIds.AnyAsync(userId => userId == currentUser.Id, cancellationToken))
    //             return Forbid();

    //         if (requestedRole is not ("ADMIN" or "USER"))
    //             return BadRequest("Use role=Admin or role=User.");

    //         var user = await _userManager.FindByIdAsync(id);
    //         if (user is null)
    //             return NotFound("User not found.");

    //         var makeAdmin = requestedRole == "ADMIN";
    //         var isAdmin = await adminUserIds.AnyAsync(userId => userId == user.Id, cancellationToken);
    //         if (isAdmin == makeAdmin)
    //             return NoContent();

    //         if (!makeAdmin && user.LockoutEnd != AdministrativeLockoutEnd &&
    //             !await activeAdminUserIds.AnyAsync(userId => userId != user.Id, cancellationToken))
    //             return Conflict("The last platform admin with an active account cannot be demoted.");

    //         var result = makeAdmin
    //             ? await _userManager.AddToRoleAsync(user, AdminRole)
    //             : await _userManager.RemoveFromRoleAsync(user, AdminRole);

    //         if (!result.Succeeded)
    //         {
    //             if (result.Errors.Any(error => error.Code is "ConcurrencyFailure" or "UserAlreadyInRole" or "UserNotInRole"))
    //                 return Conflict("The user's role changed during this request. Reload and try again.");

    //             return BadRequest(result.Errors);
    //         }

    //         _context.Notifications.Add(new Notification
    //         {
    //             RecipientUserId = user.Id,
    //             ActorUserId = currentUser.Id,
    //             Msg = $"Your account role was changed to {(makeAdmin ? "Admin" : "User")}."
    //         });
    //         await _context.SaveChangesAsync(cancellationToken);
    //         await transaction.CommitAsync(cancellationToken);
    //         await _hubContext.SendNotificationsUpdatedToUsersAsync([user.Id]);
    //         return NoContent();
    //     }
    //     catch (Exception exception) when (exception.GetBaseException() is SqlException { Number: 1205 or 2601 or 2627 })
    //     {
    //         return Conflict("Another request changed roles at the same time. Reload and try again.");
    //     }
    // }

    [HttpPut("{id}/status")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> UpdateUserStatus(
        string id, [FromBody] AdminUpdateUserStatusDto request, CancellationToken cancellationToken)
    {
        var currentUser = await _userManager.GetUserAsync(User);
        if (currentUser is null)
            return Unauthorized();

        var status = request.Status.Trim().ToUpperInvariant();

        try
        {
            await using var transaction = await _context.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);
            var activeAdminUserIds = SelectActiveAdminUserIds(_context);
            if (!await activeAdminUserIds.AnyAsync(userId => userId == currentUser.Id, cancellationToken))
                return Forbid();

            if (status is not ("ACTIVE" or "SUSPENDED"))
                return BadRequest("Use status=Active or status=Suspended.");

            var user = await _userManager.FindByIdAsync(id);
            if (user is null)
                return NotFound("User not found.");

            if (await IsBannedAsync(user))
                return Conflict("A banned account cannot be reactivated or suspended.");

            var suspend = status == "SUSPENDED";
            var isSuspended = user.LockoutEnd == AdministrativeLockoutEnd;
            if (suspend == isSuspended)
                return NoContent();

            if (suspend && await activeAdminUserIds.AnyAsync(userId => userId == user.Id, cancellationToken) &&
                !await activeAdminUserIds.AnyAsync(userId => userId != user.Id, cancellationToken))
                return Conflict("The last platform admin with an active account cannot be suspended.");

            var transfers = suspend
                ? await _automaticOwnership.PrepareTransfersAsync(user.Id, currentUser.Id,
                    requireSuccessorForEveryWorkspace: false, cancellationToken)
                : null;
            if (suspend)
            {
                user.LockoutEnabled = true;
                AccountSessions.Revoke(user);
            }

            user.LockoutEnd = suspend ? AdministrativeLockoutEnd : null;
            var result = await _userManager.UpdateAsync(user);
            if (!result.Succeeded)
            {
                if (result.Errors.Any(error => error.Code == "ConcurrencyFailure"))
                    return Conflict("The user was changed by another request. Reload and try again.");

                return BadRequest(result.Errors);
            }

            _context.Notifications.Add(new Notification
            {
                RecipientUserId = user.Id,
                ActorUserId = currentUser.Id,
                Msg = suspend
                    ? "Your account has been suspended by an administrator."
                    : "Your account suspension has been lifted by an administrator."
            });
            await _context.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);

            if (suspend)
            {
                try
                {
                    await _hubContext.SendNotificationsUpdatedToUsersAsync([user.Id]);
                }
                finally
                {
                    _connections.AbortConnections(user.Id);
                }
            }
            else
                await _hubContext.SendNotificationsUpdatedToUsersAsync([user.Id]);

            await _hubContext.SendAdminDashboardChangedToAdminsAsync(_context, cancellationToken);
            if (transfers is not null)
                await _automaticOwnership.NotifyAsync(transfers);
            return NoContent();
        }
        catch (Exception exception) when (exception is DbUpdateConcurrencyException ||
            exception.GetBaseException() is SqlException { Number: 1205 })
        {
            return Conflict("Another request changed this account at the same time. Reload and try again.");
        }
    }

    [HttpPut("{id}/ban")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> BanUser(
        string id, [FromBody] AdminBanUserDto request, CancellationToken cancellationToken)
    {
        var currentUser = await _userManager.GetUserAsync(User);
        if (currentUser is null)
            return Unauthorized();

        try
        {
            await using var transaction = await _context.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);
            var activeAdminUserIds = SelectActiveAdminUserIds(_context);
            if (!await activeAdminUserIds.AnyAsync(userId => userId == currentUser.Id, cancellationToken))
                return Forbid();

            var user = await _userManager.FindByIdAsync(id);
            if (user is null)
                return NotFound("User not found.");

            if (await IsBannedAsync(user))
                return NoContent();

            if (await activeAdminUserIds.AnyAsync(userId => userId == user.Id, cancellationToken) &&
                !await activeAdminUserIds.AnyAsync(userId => userId != user.Id, cancellationToken))
                return Conflict("The last platform admin with an active account cannot be banned.");

            var transfers = await _automaticOwnership.PrepareTransfersAsync(user.Id, currentUser.Id,
                requireSuccessorForEveryWorkspace: true, cancellationToken);
            if (transfers is null)
                return Conflict("Transfer ownership of the user's organization workspaces before banning the account.");

            user.LockoutEnabled = true;
            user.LockoutEnd = AdministrativeLockoutEnd;
            AccountSessions.Revoke(user);

            // Store the ban reason in a named Identity record without exposing it as a claim.
            var result = await _userManager.SetAuthenticationTokenAsync(user, ModerationProvider, BanReasonToken, request.Reason.Trim());
            if (!result.Succeeded)
            {
                if (result.Errors.Any(error => error.Code == "ConcurrencyFailure"))
                    return Conflict("The user was changed by another request. Reload and try again.");

                return BadRequest(result.Errors);
            }

            _context.Notifications.Add(new Notification
            {
                RecipientUserId = user.Id,
                ActorUserId = currentUser.Id,
                Msg = $"Your account has been banned. Reason: {request.Reason.Trim()}"
            });
            await _context.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);

            try
            {
                await _hubContext.SendNotificationsUpdatedToUsersAsync([user.Id]);
            }
            finally
            {
                _connections.AbortConnections(user.Id);
            }

            await _hubContext.SendAdminDashboardChangedToAdminsAsync(_context, cancellationToken);
            await _automaticOwnership.NotifyAsync(transfers);
            return NoContent();
        }
        catch (Exception exception) when (exception is DbUpdateConcurrencyException ||
            exception.GetBaseException() is SqlException { Number: 1205 or 2601 or 2627 })
        {
            return Conflict("Another request changed this account at the same time. Reload and try again.");
        }
    }

    [HttpPost("{id}/reset-password")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    [ProducesResponseType(StatusCodes.Status503ServiceUnavailable)]
    public async Task<IActionResult> RequestPasswordReset(string id, CancellationToken cancellationToken)
    {
        var user = await _userManager.FindByIdAsync(id);
        if (user is null)
            return NotFound("User not found.");

        if (!user.EmailConfirmed || string.IsNullOrWhiteSpace(user.Email) ||
            user.LockoutEnd == AdministrativeLockoutEnd)
            return Conflict("Password reset requires an active account with a confirmed email.");

        var currentUser = await _userManager.GetUserAsync(User);
        if (currentUser is null)
            return Unauthorized();

        if (!await _accountEmail.SendPasswordResetEmailAsync(user))
            return StatusCode(StatusCodes.Status503ServiceUnavailable, "The password reset email could not be sent.");

        _context.Notifications.Add(new Notification
        {
            RecipientUserId = user.Id,
            ActorUserId = currentUser.Id,
            Msg = "An administrator requested a password reset for your account. Check your email for the reset link."
        });
        await _context.SaveChangesAsync(cancellationToken);
        await _hubContext.SendNotificationsUpdatedToUsersAsync([user.Id]);

        return NoContent();
    }

    [HttpPost("{id}/reset-2fa")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> ResetTwoFactor(
        string id, [FromBody] AdminResetTwoFactorDto request, CancellationToken cancellationToken)
    {
        var currentUser = await _userManager.GetUserAsync(User);
        if (currentUser is null)
            return Unauthorized();

        await using var transaction = await _context.Database.BeginTransactionAsync(cancellationToken);
        var user = await _userManager.FindByIdAsync(id);
        if (user is null)
            return NotFound("User not found.");
        if (!user.TwoFactorEnabled || user.LockoutEnd == AdministrativeLockoutEnd)
            return Conflict("Two-factor reset requires an active account with two-factor authentication enabled.");

        user.TwoFactorEnabled = false;
        AccountSessions.Revoke(user);
        var reset = await _userManager.ResetAuthenticatorKeyAsync(user);
        if (!reset.Succeeded)
            return Conflict("The account changed during the reset. Reload and try again.");

        if (await _userManager.GenerateNewTwoFactorRecoveryCodesAsync(user, 0) is null)
            return Conflict("Recovery codes could not be cleared. Try again.");

        var audit = await _userManager.SetAuthenticationTokenAsync(
            user, ModerationProvider, "TwoFactorResetVerification", request.VerificationNote.Trim());
        if (!audit.Succeeded)
            return Conflict("The verification note could not be saved. Try again.");

        _context.Notifications.Add(new Notification
        {
            RecipientUserId = user.Id,
            ActorUserId = currentUser.Id,
            Msg = $"An administrator reset your two-factor authentication. Note: {request.VerificationNote.Trim()}"
        });
        await _context.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        try
        {
            await _hubContext.SendNotificationsUpdatedToUsersAsync([user.Id]);
        }
        finally
        {
            _connections.AbortConnections(user.Id);
        }

        return NoContent();
    }

    [HttpGet("export")]
    [ProducesResponseType(typeof(FileContentResult), StatusCodes.Status200OK, "text/csv")]
    public async Task<IActionResult> Export(CancellationToken cancellationToken)
    {
        var users = await SelectUsers(_context.Users.AsNoTracking()).ToListAsync(cancellationToken);
        Response.Headers.CacheControl = "no-store";
        return File(AdminUserExportFiles.WriteCsv(users), "text/csv; charset=utf-8", "registered-users.csv");
    }

    private IQueryable<AdminUserDto> SelectUsers(IQueryable<ApplicationUser> users, string? role = null)
    {
        var adminUserIds = SelectAdminUserIds(_context);

        if (role is "ADMIN" or "USER")
        {
            var isAdmin = role == "ADMIN";
            users = users.Where(user => adminUserIds.Contains(user.Id) == isAdmin);
        }

        return users.OrderBy(user => user.FullName)
            .ThenBy(user => user.Id)
            .Select(user => new AdminUserDto(
                user.Id,
                user.FullName,
                user.Email,
                adminUserIds.Contains(user.Id) ? AdminRole : "User",
                user.LockoutEnd != AdministrativeLockoutEnd ? "Active" :
                    _context.UserTokens.Any(token => token.UserId == user.Id &&
                        token.LoginProvider == ModerationProvider && token.Name == BanReasonToken) ? "Banned" : "Suspended",
                user.CreatedAt, user.LastActiveAt,
                user.WorkspaceMemberships.Count,
                _context.SavingGoals.Count(goal => goal.Workspace.Type == WorkspaceType.Organization &&
                    (goal.CreatedByUserId == user.Id || goal.Contributions.Any(contribution => contribution.CreatedByUserId == user.Id))),
                user.EmailConfirmed, user.TwoFactorEnabled));
    }

    private async Task<bool> IsBannedAsync(ApplicationUser user) =>
        await _userManager.GetAuthenticationTokenAsync(user, ModerationProvider, BanReasonToken) is not null;
}
