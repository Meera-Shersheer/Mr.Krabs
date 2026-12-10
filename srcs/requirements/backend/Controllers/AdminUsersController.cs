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

    [HttpGet("export")]
    [ProducesResponseType(typeof(FileContentResult), StatusCodes.Status200OK, "text/csv")]
    public async Task<IActionResult> Export(CancellationToken cancellationToken)
    {
        var users = await _context.Users.AsNoTracking()
            .OrderBy(user => user.FullName)
            .ThenBy(user => user.Id)
            .Select(user => new AdminUserExportRowDto(
                user.Id,
                user.FullName,
                user.Email,
                _context.UserRoles.Any(userRole => userRole.UserId == user.Id &&
                    _context.Roles.Any(role => role.Id == userRole.RoleId && role.NormalizedName == "ADMIN"))
                    ? "Admin"
                    : "User",
                user.WorkspaceMemberships.Count,
                _context.SavingGoals.Count(goal => goal.Workspace.Type == WorkspaceType.Organization &&
                    (goal.CreatedByUserId == user.Id || goal.Contributions.Any(contribution => contribution.CreatedByUserId == user.Id)))))
            .ToListAsync(cancellationToken);

        Response.Headers.CacheControl = "no-store";
        return File(AdminUserExportFiles.WriteCsv(users), "text/csv; charset=utf-8", "registered-users.csv");
    }
}
