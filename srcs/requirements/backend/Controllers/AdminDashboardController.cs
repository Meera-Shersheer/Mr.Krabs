using System.Data;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using backend.Data;
using backend.Dtos;
using backend.Models;
using backend.Services;

namespace backend.Controllers;

[Authorize(Policy = ActiveAdminRequirement.PolicyName)]
[Route("api/admin/dashboard")]
[ApiController]
public class AdminDashboardController : ControllerBase
{
    private readonly AppDbContext _context;
    private readonly IHostEnvironment _environment;

    public AdminDashboardController(AppDbContext context, IHostEnvironment environment)
    {
        _context = context;
        _environment = environment;
    }

    [HttpGet]
    [ProducesResponseType<AdminDashboardSummaryDto>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<AdminDashboardSummaryDto>> GetSummary(CancellationToken cancellationToken)
    {
        await using var transaction = await _context.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);
        var summary = await ReadSummaryAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        Response.Headers.CacheControl = "no-store";
        return Ok(summary);
    }

    [HttpGet("spending")]
    [ProducesResponseType<AdminDashboardSpendingDto>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<AdminDashboardSpendingDto>> GetSpending(
        CancellationToken cancellationToken, [FromQuery] decimal othersThresholdPercent = 3m)
    {

        if (!IsValidSpendingThreshold(othersThresholdPercent))
            return BadRequest("The Others threshold must be between 0 and 100 percent.");

        var spending = await ReadSpendingAsync(othersThresholdPercent, cancellationToken);
        Response.Headers.CacheControl = "no-store";
        return Ok(spending);
    }

    [HttpGet("export")]
    [ProducesResponseType(typeof(FileContentResult), StatusCodes.Status200OK, "text/csv", "application/pdf")]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> Export(
        CancellationToken cancellationToken, [FromQuery] string format = "csv", [FromQuery] decimal othersThresholdPercent = 3m, [FromQuery] string? timeZone = null)
    {
        if (format is not ("csv" or "pdf"))
            return BadRequest("Use format=csv or format=pdf.");

        if (!IsValidSpendingThreshold(othersThresholdPercent))
            return BadRequest("The Others threshold must be between 0 and 100 percent.");

        await using var transaction = await _context.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);
        var summary = await ReadSummaryAsync(cancellationToken);
        var spending = await ReadSpendingAsync(othersThresholdPercent, cancellationToken);
        var workspaces = await AdminWorkspaceQueries.ReadDetailsAsync(_context, _context.Workspaces.AsNoTracking(), cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        Response.Headers.CacheControl = "no-store";
        if (format == "pdf")
            return File(AdminDashboardExportFiles.WritePdf(summary, spending, workspaces, timeZone), "application/pdf", "admin-dashboard.pdf");

        return File(AdminDashboardExportFiles.WriteCsv(summary, spending, workspaces), "text/csv; charset=utf-8", "admin-dashboard.csv");
    }

    private static bool IsValidSpendingThreshold(decimal threshold) => threshold is >= 0m and <= 100m;

    private async Task<AdminDashboardSummaryDto> ReadSummaryAsync(CancellationToken cancellationToken)
    {
        var totalUsers = await _context.Users.CountAsync(cancellationToken);
        var lockedAccounts = _context.Users.Where(user => user.LockoutEnd == AdminAccountQueries.AdministrativeLockoutEnd);
        var lockedCount = await lockedAccounts.CountAsync(cancellationToken);
        var bannedCount = await lockedAccounts.CountAsync(user => _context.UserTokens.Any(token =>
            token.UserId == user.Id && token.LoginProvider == AdminAccountQueries.ModerationProvider &&
            token.Name == AdminAccountQueries.BanReasonToken), cancellationToken);

        var totalWorkspaces = await _context.Workspaces.CountAsync(cancellationToken);
        var memberCount = await _context.WorkspaceMembers.CountAsync(cancellationToken);
        var sharedGoals = _context.SavingGoals.Where(goal => goal.Workspace.Type == WorkspaceType.Organization);
        var totalSharedGoals = await sharedGoals.CountAsync(cancellationToken);
        var activeSharedGoals = await sharedGoals.CountAsync(goal => goal.SavedAmount < goal.TargetAmount, cancellationToken);

        return new AdminDashboardSummaryDto
        {
            TotalUsers = totalUsers,
            ActiveAccounts = totalUsers - lockedCount,
            SuspendedAccounts = lockedCount - bannedCount,
            BannedAccounts = bannedCount,
            TotalWorkspaces = totalWorkspaces,
            AverageMembersPerWorkspace = totalWorkspaces == 0 ? 0m : Math.Round((decimal)memberCount / totalWorkspaces, 2),
            ActiveSharedGoals = activeSharedGoals,
            GoalCompletionRatePercent = totalSharedGoals == 0 ? 0m :
                Math.Round(100m * (totalSharedGoals - activeSharedGoals) / totalSharedGoals, 2)
        };
    }

    private async Task<AdminDashboardSpendingDto> ReadSpendingAsync(decimal othersThresholdPercent, CancellationToken cancellationToken)
    {
        var workspaceCategoryTotals = await _context.Transactions
            .Where(transaction => transaction.Type == TransactionType.Expense)
            .GroupBy(transaction => new { transaction.CategoryId, transaction.Category.Name })
            .OrderBy(group => group.Key.CategoryId)
            .Select(group => new { group.Key.Name, Amount = group.Sum(transaction => transaction.Amount) })
            .ToListAsync(cancellationToken);

        // Categories are workspace-specific. Combine names that differ only by case or outer spaces.
        var categoryTotals = workspaceCategoryTotals
            .GroupBy(category => category.Name.Trim(), StringComparer.OrdinalIgnoreCase)
            .Select(group => new { Name = group.Key, Amount = group.Sum(category => category.Amount) })
            .OrderByDescending(category => category.Amount)
            .ThenBy(category => category.Name, StringComparer.OrdinalIgnoreCase)
            .ToList();

        var totalExpenses = categoryTotals.Sum(category => category.Amount);
        var categories = new List<AdminSpendingCategoryDto>();
        var breakdown = new List<AdminSpendingCategoryDto>();

        foreach (var category in categoryTotals)
        {
            var share = totalExpenses > 0m ? category.Amount / totalExpenses * 100m : 0m;
            var item = new AdminSpendingCategoryDto(category.Name, category.Amount,
                Math.Round(share, 2, MidpointRounding.AwayFromZero));

            if (share < othersThresholdPercent)
                breakdown.Add(item);
            else
                categories.Add(item);
        }

        AdminSpendingOthersDto? others = null;
        if (breakdown.Count > 0)
        {
            var amount = breakdown.Sum(category => category.Amount);
            var share = totalExpenses > 0m ? amount / totalExpenses * 100m : 0m;
            others = new AdminSpendingOthersDto(amount, Math.Round(share, 2, MidpointRounding.AwayFromZero), breakdown);
        }

        return new AdminDashboardSpendingDto(totalExpenses, othersThresholdPercent, categories, others);
    }
}
