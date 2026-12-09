using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using backend.Data;
using backend.Dtos;
using backend.Models;

namespace backend.Controllers;

// TODO(auth-merge): Enforce Admin role/policy authorization after merging auth branch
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

        var summary = new AdminDashboardSummaryDto
        {
            TotalUsers = await _context.Users.CountAsync(cancellationToken),
            TotalWorkspaces = await _context.Workspaces.CountAsync(cancellationToken)
        };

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

        if (othersThresholdPercent is < 0m or > 100m)
            return BadRequest("The Others threshold must be between 0 and 100 percent.");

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

        Response.Headers.CacheControl = "no-store";
        return Ok(new AdminDashboardSpendingDto(totalExpenses, othersThresholdPercent, categories, others));
    }
}
