using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Authorization;
using backend.Data;
using backend.Models;
using backend.Dtos;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Identity;


namespace backend.Controllers;
[Authorize]
[ApiController]
[Route("api/workspaces/{workspaceId}/dashboard")]//sets url

public class DashboardController : ControllerBase
{
	private readonly AppDbContext _context;
	private readonly UserManager<ApplicationUser> _userManager;
	private bool IsInvalidDateRange(DateOnly? startDate, DateOnly? endDate)
	{
		return startDate.HasValue &&
			endDate.HasValue &&
			startDate.Value > endDate.Value;
	}

	private async Task<ActionResult?> CheckWorkspaceAccess(int workspaceId)
	{
		var currentUser = await _userManager.GetUserAsync(User);

		if (currentUser == null)
			return Unauthorized();

		var workspaceExists = await _context.Workspaces
			.AnyAsync(w => w.Id == workspaceId);

		if (!workspaceExists)
			return NotFound("Workspace not found.");

		var memberExists = await _context.WorkspaceMembers
			.AnyAsync(m =>
				m.WorkspaceId == workspaceId &&
				m.UserId == currentUser.Id);

		if (!memberExists)
			return Forbid();

		return null;
	}

	private IQueryable<Transaction> GetFilteredTransactions(int workspaceId, TransactionType type, DateOnly? startDate, DateOnly? endDate)
	{
		var transactions = _context.Transactions.Where(
			t => t.WorkspaceId == workspaceId &&
				t.Type == type);

		if (startDate.HasValue)
			transactions = transactions.Where(t => t.Date >= startDate.Value);

		if (endDate.HasValue)
			transactions = transactions.Where(t => t.Date <= endDate.Value);

		return transactions;
	}
	public DashboardController(AppDbContext context, UserManager<ApplicationUser> userManager)
	{
		_context = context;
		_userManager = userManager;
	}

	[HttpGet("income")]
	public async Task<ActionResult<decimal>> GetIncome([FromRoute] int workspaceId,[FromQuery] DateOnly? startDate,
		[FromQuery] DateOnly? endDate)	
	{
		var accessError = await CheckWorkspaceAccess(workspaceId);
		if (accessError != null)
			return accessError;
	
		if (IsInvalidDateRange(startDate, endDate))
    		return BadRequest("Start date cannot be after end date.");

		var income = GetFilteredTransactions(workspaceId, TransactionType.Income, startDate, endDate);
		var totalIncome = await income.SumAsync(t => t.Amount);

		return Ok(totalIncome);
	}

	[HttpGet("expense")]
	public  async Task<ActionResult<decimal>> GetExpenses([FromRoute] int workspaceId, [FromQuery] DateOnly? startDate, [FromQuery] DateOnly? endDate)
	{
		var accessError = await CheckWorkspaceAccess(workspaceId);
		if (accessError != null)
			return accessError;
		
		if (IsInvalidDateRange(startDate, endDate))
    		return BadRequest("Start date cannot be after end date.");
		var expenses = GetFilteredTransactions(workspaceId, TransactionType.Expense, startDate, endDate);
		var totalExpenses = await expenses.SumAsync(t => t.Amount);

		return Ok(totalExpenses);
	}

	[HttpGet("balance")]
	public async Task<ActionResult<decimal>> GetBalance([FromRoute] int workspaceId, [FromQuery] DateOnly? startDate, [FromQuery] DateOnly? endDate)
	{
		var accessError = await CheckWorkspaceAccess(workspaceId);
		if (accessError != null)
			return accessError;

		if (IsInvalidDateRange(startDate, endDate))
    		return BadRequest("Start date cannot be after end date.");
		
		var income = GetFilteredTransactions(workspaceId, TransactionType.Income, startDate, endDate);
		var totalIncome = await income.SumAsync(t => t.Amount);
		
		var expenses = GetFilteredTransactions(workspaceId, TransactionType.Expense, startDate, endDate);
		var totalExpenses = await expenses.SumAsync(t => t.Amount);

		var balance = totalIncome - totalExpenses;
		return Ok(balance);
	}

	[HttpGet("expenses-by-category")]
	public async Task<IActionResult> GetExpensesByCategory([FromRoute] int workspaceId, [FromQuery] DateOnly? startDate,
    [FromQuery] DateOnly? endDate)
	{
		var accessError = await CheckWorkspaceAccess(workspaceId);
		if (accessError != null)
			return accessError;

		if (IsInvalidDateRange(startDate, endDate))
    		return BadRequest("Start date cannot be after end date.");
		var expenses = GetFilteredTransactions(workspaceId, TransactionType.Expense, startDate, endDate);
		var result = expenses.GroupBy(t => new
		{
			t.CategoryId,
			t.Category.Name
		})
		.Select(g => new
		{
			CategoryId = g.Key.CategoryId,
			CategoryName = g.Key.Name,
			Total = g.Sum(t => t.Amount)
		});

		var categoryResult = await result.ToListAsync();
		return Ok(categoryResult);
	}

	[HttpGet("expenses-over-time")]
	public async Task<IActionResult> GetExpensesOverTime([FromRoute] int workspaceId, [FromQuery] DateOnly? startDate,[FromQuery] DateOnly? endDate)	
	{
		var accessError = await CheckWorkspaceAccess(workspaceId);
		if (accessError != null)
			return accessError;
		
		if (IsInvalidDateRange(startDate, endDate))
    		return BadRequest("Start date cannot be after end date.");
		var expenses = GetFilteredTransactions(workspaceId, TransactionType.Expense, startDate, endDate);
		var monthlyGroups = expenses.GroupBy(t => new
		{
			t.Date.Year,
			t.Date.Month
		});

		var result = monthlyGroups.Select(g => new
		{
			Year = g.Key.Year,
			Month = g.Key.Month,
			Total = g.Sum(t => t.Amount)
		});

		var monthlyExpenses = await result
			.OrderBy(x => x.Year)
			.ThenBy(x => x.Month)
			.ToListAsync();

		return Ok(monthlyExpenses);
	}
}