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
        var adminUserIds = _context.UserRoles
            .Where(userRole => _context.Roles.Any(role => role.Id == userRole.RoleId && role.NormalizedName == "ADMIN"))
            .Select(userRole => userRole.UserId);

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
                adminUserIds.Contains(user.Id) ? "Admin" : "User",
                user.WorkspaceMemberships.Count,
                _context.SavingGoals.Count(goal => goal.Workspace.Type == WorkspaceType.Organization &&
                    (goal.CreatedByUserId == user.Id || goal.Contributions.Any(contribution => contribution.CreatedByUserId == user.Id)))));
    }
}
