using System.Data;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using backend.Data;
using backend.Dtos;
using backend.Models;
using backend.Services;

namespace backend.Controllers;

// TODO(auth-merge): Enforce Admin role/policy authorization after merging auth branch
[Route("api/admin/users")]
[ApiController]
public class AdminUsersController : ControllerBase
{
    private const string AdminRole = "Admin";
    private const string ModerationProvider = "AdminModeration";
    private const string BanReasonToken = "BanReason";

    // Administrative lockouts last until reactivation, which is available only for suspensions.
    private static readonly DateTimeOffset SuspensionLockoutEnd = DateTimeOffset.MaxValue;

    private readonly AppDbContext _context;
    private readonly UserManager<ApplicationUser> _userManager;

    public AdminUsersController(AppDbContext context, UserManager<ApplicationUser> userManager)
    {
        _context = context;
        _userManager = userManager;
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

    [HttpPost]
    [ProducesResponseType<AdminUserDto>(StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<AdminUserDto>> CreateUser(
        [FromBody] AdminCreateUserDto request, CancellationToken cancellationToken)
    {
        if (!string.Equals(request.Role.Trim(), "User", StringComparison.OrdinalIgnoreCase))
            return BadRequest("Only the User role is supported before admin authorization is enabled.");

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
            result = await _userManager.CreateAsync(user, request.Password);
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

        Response.Headers.CacheControl = "no-store";
        return StatusCode(StatusCodes.Status201Created,
            new AdminUserDto(user.Id, user.FullName, user.Email, "User", WorkspaceCount: 1, SharedGoalCount: 0));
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
        if (!string.Equals(user.Email, email, StringComparison.OrdinalIgnoreCase) && await IsBannedAsync(user))
            return Conflict("The email of a banned user cannot be changed.");

        var existingUser = await _userManager.FindByEmailAsync(email);
        if (existingUser is not null && existingUser.Id != user.Id)
            return Conflict("A user with this email already exists.");

        if (!string.Equals(user.Email, email, StringComparison.OrdinalIgnoreCase))
            user.EmailConfirmed = false;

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

        Response.Headers.CacheControl = "no-store";
        return Ok(updatedUser);
    }

    [Authorize]
    [HttpPut("{id}/role")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> UpdateUserRole(
        string id, [FromBody] AdminUpdateUserRoleDto request, CancellationToken cancellationToken)
    {
        var currentUser = await _userManager.GetUserAsync(User);
        if (currentUser is null)
            return Unauthorized();

        var requestedRole = request.Role.Trim().ToUpperInvariant();

        try
        {
            // Keep the permission check, last-admin count, and role write in the same transaction.
            await using var transaction = await _context.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);
            var adminUserIds = SelectAdminUserIds();
            var activeAdminUserIds = SelectActiveAdminUserIds();
            if (!await activeAdminUserIds.AnyAsync(userId => userId == currentUser.Id, cancellationToken))
                return Forbid();

            if (requestedRole is not ("ADMIN" or "USER"))
                return BadRequest("Use role=Admin or role=User.");

            var user = await _userManager.FindByIdAsync(id);
            if (user is null)
                return NotFound("User not found.");

            var makeAdmin = requestedRole == "ADMIN";
            var isAdmin = await adminUserIds.AnyAsync(userId => userId == user.Id, cancellationToken);
            if (isAdmin == makeAdmin)
                return NoContent();

            if (!makeAdmin && user.LockoutEnd != SuspensionLockoutEnd &&
                !await activeAdminUserIds.AnyAsync(userId => userId != user.Id, cancellationToken))
                return Conflict("The last platform admin with an active account cannot be demoted.");

            var result = makeAdmin
                ? await _userManager.AddToRoleAsync(user, AdminRole)
                : await _userManager.RemoveFromRoleAsync(user, AdminRole);

            if (!result.Succeeded)
            {
                if (result.Errors.Any(error => error.Code is "ConcurrencyFailure" or "UserAlreadyInRole" or "UserNotInRole"))
                    return Conflict("The user's role changed during this request. Reload and try again.");

                return BadRequest(result.Errors);
            }

            await transaction.CommitAsync(cancellationToken);
            return NoContent();
        }
        catch (Exception exception) when (exception.GetBaseException() is SqlException { Number: 1205 or 2601 or 2627 })
        {
            return Conflict("Another request changed roles at the same time. Reload and try again.");
        }
    }

    [Authorize]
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
            var activeAdminUserIds = SelectActiveAdminUserIds();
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
            var isSuspended = user.LockoutEnd == SuspensionLockoutEnd;
            if (suspend == isSuspended)
                return NoContent();

            if (suspend && await activeAdminUserIds.AnyAsync(userId => userId == user.Id, cancellationToken) &&
                !await activeAdminUserIds.AnyAsync(userId => userId != user.Id, cancellationToken))
                return Conflict("The last platform admin with an active account cannot be suspended.");

            if (suspend)
                user.LockoutEnabled = true;

            user.LockoutEnd = suspend ? SuspensionLockoutEnd : null;
            var result = await _userManager.UpdateAsync(user);
            if (!result.Succeeded)
            {
                if (result.Errors.Any(error => error.Code == "ConcurrencyFailure"))
                    return Conflict("The user was changed by another request. Reload and try again.");

                return BadRequest(result.Errors);
            }

            await transaction.CommitAsync(cancellationToken);
            return NoContent();
        }
        catch (Exception exception) when (exception.GetBaseException() is SqlException { Number: 1205 })
        {
            return Conflict("Another request changed this account at the same time. Reload and try again.");
        }
    }

    [Authorize]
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
            var activeAdminUserIds = SelectActiveAdminUserIds();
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

            var ownsOrganization = await _context.WorkspaceMembers.AnyAsync(member =>
                member.UserId == user.Id && member.Role == WorkspaceRole.Owner &&
                member.Workspace.Type == WorkspaceType.Organization, cancellationToken);
            if (ownsOrganization)
                return Conflict("Transfer ownership of the user's organization workspaces before banning the account.");

            user.LockoutEnabled = true;
            user.LockoutEnd = SuspensionLockoutEnd;

            // Store the ban reason in a named Identity record without exposing it as a claim.
            var result = await _userManager.SetAuthenticationTokenAsync(user, ModerationProvider, BanReasonToken, request.Reason.Trim());
            if (!result.Succeeded)
            {
                if (result.Errors.Any(error => error.Code == "ConcurrencyFailure"))
                    return Conflict("The user was changed by another request. Reload and try again.");

                return BadRequest(result.Errors);
            }

            await transaction.CommitAsync(cancellationToken);
            return NoContent();
        }
        catch (Exception exception) when (exception.GetBaseException() is SqlException { Number: 1205 or 2601 or 2627 })
        {
            return Conflict("Another request changed this account at the same time. Reload and try again.");
        }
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
        var adminUserIds = SelectAdminUserIds();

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
                user.WorkspaceMemberships.Count,
                _context.SavingGoals.Count(goal => goal.Workspace.Type == WorkspaceType.Organization &&
                    (goal.CreatedByUserId == user.Id || goal.Contributions.Any(contribution => contribution.CreatedByUserId == user.Id)))));
    }

    private async Task<bool> IsBannedAsync(ApplicationUser user) =>
        await _userManager.GetAuthenticationTokenAsync(user, ModerationProvider, BanReasonToken) is not null;

    private IQueryable<string> SelectAdminUserIds() =>
        _context.UserRoles
            .Where(userRole => _context.Roles.Any(role => role.Id == userRole.RoleId && role.NormalizedName == "ADMIN"))
            .Select(userRole => userRole.UserId);

    private IQueryable<string> SelectActiveAdminUserIds()
    {
        var adminUserIds = SelectAdminUserIds();
        return _context.Users
            .Where(user => user.LockoutEnd != SuspensionLockoutEnd && adminUserIds.Contains(user.Id))
            .Select(user => user.Id);
    }
}
