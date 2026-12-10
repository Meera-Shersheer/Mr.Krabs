using Microsoft.AspNetCore.Mvc;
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

    public AdminUsersController(AppDbContext context)
    {
        _context = context;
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
