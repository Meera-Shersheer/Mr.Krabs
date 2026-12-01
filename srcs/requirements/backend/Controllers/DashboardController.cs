using System.Data;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Authorization;
using backend.Data;
using backend.Models;
using backend.Dtos;
using backend.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Identity;


namespace backend.Controllers;
[Authorize]
[ApiController]
[Route("api/workspaces/{workspaceId}/dashboard")]

public class DashboardController : ControllerBase
{
	private readonly AppDbContext _context;
	private readonly UserManager<ApplicationUser> _userManager;
	private readonly ILogger<DashboardController> _logger;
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
	public DashboardController(AppDbContext context, UserManager<ApplicationUser> userManager,
		ILogger<DashboardController> logger)
	{
		_context = context;
		_userManager = userManager;
		_logger = logger;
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
		
		// Read both sides of the period balance in one query.
		var transactions = WorkspaceTransactions(workspaceId)
			.Where(row => (row.Type == TransactionType.Income || row.Type == TransactionType.Expense) &&
				(!startDate.HasValue || row.Date >= startDate) && (!endDate.HasValue || row.Date <= endDate));
		var balance = await transactions.SumAsync(row => row.Type == TransactionType.Income ? row.Amount : -row.Amount);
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
			t.Category.Name,
			CategoryWorkspaceId = t.Category.WorkspaceId
		})
		.Select(g => new
		{
			g.Key.CategoryId,
			CategoryName = g.Key.Name,
			g.Key.CategoryWorkspaceId,
			Total = g.Sum(t => t.Amount)
		});

		var categoryResult = await result.ToListAsync();
		// Check the same rows we return so a foreign category name stays private.
		if (categoryResult.Any(row => row.CategoryWorkspaceId != workspaceId))
			return Conflict("A transaction references a category outside this workspace.");

		return Ok(categoryResult.Select(row => new { row.CategoryId, row.CategoryName, row.Total }));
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

	[HttpGet("report")]
	public async Task<IActionResult> GetReport(int workspaceId, [FromQuery] DateOnly? startDate,
		[FromQuery] DateOnly? endDate, [FromQuery] int? categoryId, [FromQuery] string format = "json")
	{
		if (startDate is not { } start || endDate is not { } end ||
			end.DayNumber < start.DayNumber || end.DayNumber - start.DayNumber > 3660)
			return BadRequest("Provide an inclusive startDate and endDate in order, at most 3660 days apart.");
		if (categoryId is <= 0 || format is not ("json" or "csv" or "pdf"))
			return BadRequest("Provide a positive categoryId or omit it, and use format=json, csv, or pdf.");

		await using var transaction = await _context.Database.BeginTransactionAsync(IsolationLevel.Serializable);
		var accessError = await CheckWorkspaceAccess(workspaceId);
		if (accessError is not null)
			return accessError;

		var workspaceCategories = WorkspaceCategories(workspaceId);
		IReadOnlyList<DashboardCategory> categoryOptions = [];
		// Include inactive categories in the JSON filter menu. File downloads only need the selected filter.
		if (format == "json")
			categoryOptions = await workspaceCategories.OrderBy(category => category.Name).ThenBy(category => category.Id)
				.Select(category => new DashboardCategory(category.Id, category.Name)).ToListAsync();
		string? selectedCategoryName = null;
		if (categoryId is { } selectedCategory)
		{
			selectedCategoryName = format == "json"
				? categoryOptions.FirstOrDefault(category => category.CategoryId == selectedCategory)?.Name
				: await workspaceCategories.Where(category => category.Id == selectedCategory)
					.Select(category => category.Name).SingleOrDefaultAsync();
			if (selectedCategoryName is null)
				return BadRequest("The selected category does not belong to this workspace.");
		}

		var workspaceTransactions = WorkspaceTransactions(workspaceId).Where(row => row.Date <= end);
		if (await workspaceTransactions.AnyAsync(row => row.Category.WorkspaceId != workspaceId))
			return Conflict("A transaction references a category outside this workspace.");

		var periodTransactions = workspaceTransactions.Where(row => row.Date >= start &&
			(categoryId == null || row.CategoryId == categoryId));

		var balances = await ReadBalancesAsync(workspaceTransactions, start, categoryId);
		var days = await periodTransactions.GroupBy(row => row.Date).Select(group => new DashboardDay(group.Key,
			group.Sum(row => row.Type == TransactionType.Income ? row.Amount : 0m),
			group.Sum(row => row.Type == TransactionType.Expense ? row.Amount : 0m), group.Count())).ToListAsync();
		var categories = await ReadCategoryActivityAsync(periodTransactions);
		var goals = await ReadGoalsAsync(workspaceId, end);
		// Include the start of the first budget month, even when the report starts later.
		var firstBudgetMonth = new DateOnly(start.Year, start.Month, 1);
		var budgetsOnTrack = await CountBudgetsOnTrackAsync(
			MonthlyBudgets(workspaceId, firstBudgetMonth, end, categoryId),
			workspaceTransactions.Where(row => row.Date >= firstBudgetMonth));
		await transaction.CommitAsync();

		var opening = balances?.Opening ?? 0m;
		var granularity = GetGranularity(start, end);
		var periods = GroupPeriods(start, end, granularity, days);
		var runningBalance = new List<BalancePoint>(periods.Count);
		var currentBalance = opening;
		foreach (var period in periods)
		{
			currentBalance += period.Income - period.Expense;
			runningBalance.Add(new BalancePoint(period.EndDate, currentBalance));
		}

		var income = days.Sum(row => row.Income);
		var expense = days.Sum(row => row.Expense);
		var spending = categories.Where(row => row.HasExpenses).Select(row => new CategoryTotal(row.CategoryId, row.Name,
			row.Expense, expense > 0 ? Math.Round(row.Expense / expense * 100m, 2, MidpointRounding.AwayFromZero) : 0m)).ToArray();
		var completedGoals = goals.Count(goal => goal.Allocated >= goal.TargetAmount);
		var insights = new DashboardInsights(spending.FirstOrDefault(row => row.Expense > 0), completedGoals,
			goals.Count - completedGoals, budgetsOnTrack, days.Sum(row => row.TransactionCount), categories.Count);
		var report = new DashboardReportDto(start, end, categoryId, granularity, income, expense, opening,
			balances?.WorkspaceBalance ?? 0m, goals.Sum(goal => goal.Allocated), periods, runningBalance, spending, insights, categoryOptions);

		Response.Headers.CacheControl = "no-store";
		if (format == "csv")
			return File(DashboardReportFiles.WriteCsv(report, selectedCategoryName), "text/csv; charset=utf-8", "dashboard-report.csv");
		if (format != "pdf")
			return Ok(report);

		try
		{
			return File(DashboardReportFiles.WritePdf(report, selectedCategoryName), "application/pdf", "dashboard-report.pdf");
		}
		catch (Exception error) when (error is QuestPDF.Drawing.Exceptions.DocumentLayoutException
			or QuestPDF.Drawing.Exceptions.DocumentDrawingException)
		{
			_logger.LogWarning("Dashboard PDF rendering failed ({ErrorType}).", error.GetType().Name);
			return Problem(statusCode: StatusCodes.Status422UnprocessableEntity,
				title: "This report could not be rendered as PDF. The CSV format preserves its data.");
		}
	}

	[HttpGet("saving-goals-summary")]
	public async Task<IActionResult> GetSavingGoalsSummary(int workspaceId)
	{
		await using var transaction = await _context.Database.BeginTransactionAsync(IsolationLevel.Serializable);
		var accessError = await CheckWorkspaceAccess(workspaceId);
		if (accessError is not null)
			return accessError;

		// This older route summarizes all recorded activity and the current saved amounts.
		var balances = await ReadBalancesAsync(WorkspaceTransactions(workspaceId), DateOnly.MinValue, null);
		var totalBalance = balances?.WorkspaceBalance ?? 0m;
		var goals = await ReadGoalsAsync(workspaceId, DateOnly.MaxValue);
		var allocatedToGoals = goals.Sum(goal => goal.Allocated);
		await transaction.CommitAsync();

		Response.Headers.CacheControl = "no-store";
		return Ok(new { totalBalance, allocatedToGoals, availableBalance = totalBalance - allocatedToGoals });
	}

	[HttpGet("activity-insights")]
	public async Task<IActionResult> GetInsightActivity(int workspaceId, [FromQuery] DateOnly? startDate,
		[FromQuery] DateOnly? endDate)
	{
		await using var transaction = await _context.Database.BeginTransactionAsync(IsolationLevel.Serializable);
		var accessError = await CheckWorkspaceAccess(workspaceId);
		if (accessError is not null)
			return accessError;
		if (IsInvalidDateRange(startDate, endDate))
			return BadRequest("Start date cannot be after end date.");

		var workspaceTransactions = WorkspaceTransactions(workspaceId);
		var selected = workspaceTransactions.Where(row => (!startDate.HasValue || row.Date >= startDate) &&
			(!endDate.HasValue || row.Date <= endDate));
		if (await selected.AnyAsync(row => row.Type == TransactionType.Expense && row.Category.WorkspaceId != workspaceId))
			return Conflict("A transaction references a category outside this workspace.");

		var categories = await ReadCategoryActivityAsync(selected.Where(row => row.Type == TransactionType.Expense));
		var top = categories.FirstOrDefault();
		var recordedActivity = await selected.CountAsync();
		var goals = await ReadGoalsAsync(workspaceId, DateOnly.MaxValue);
		var totalCategories = await WorkspaceCategories(workspaceId).CountAsync();

		// The older insights route checks whole budget months and current goal status.
		var today = DateOnly.FromDateTime(DateTime.Today);
		var firstMonth = startDate ?? endDate ?? today;
		var monthStart = new DateOnly(firstMonth.Year, firstMonth.Month, 1);
		var lastMonth = endDate ?? startDate ?? today;
		var monthEnd = new DateOnly(lastMonth.Year, lastMonth.Month, DateTime.DaysInMonth(lastMonth.Year, lastMonth.Month));
		var budgets = MonthlyBudgets(workspaceId, monthStart, monthEnd, null);
		var totalBudgets = await budgets.CountAsync();
		var budgetsOnTrack = await CountBudgetsOnTrackAsync(budgets,
			workspaceTransactions.Where(row => row.Date >= monthStart && row.Date <= monthEnd));
		await transaction.CommitAsync();

		Response.Headers.CacheControl = "no-store";
		return Ok(new
		{
			recordedActivity,
			topSpendingCategory = top?.Name,
			topSpendingAmount = top?.Expense ?? 0m,
			completedGoals = goals.Count(goal => goal.TargetAmount > 0 && goal.Allocated >= goal.TargetAmount),
			totalGoals = goals.Count,
			totalCategories,
			budgetsOnTrack,
			totalBudgets
		});
	}

	private IQueryable<Transaction> WorkspaceTransactions(int workspaceId) =>
		_context.Transactions.AsNoTracking().Where(row => row.WorkspaceId == workspaceId);

	private IQueryable<Category> WorkspaceCategories(int workspaceId) =>
		_context.Categories.AsNoTracking().Where(category => category.WorkspaceId == workspaceId);

	private static Task<DashboardBalances?> ReadBalancesAsync(IQueryable<Transaction> transactions, DateOnly start, int? categoryId) =>
		transactions.Where(row => row.Type == TransactionType.Income || row.Type == TransactionType.Expense)
			.GroupBy(_ => 1).Select(group => new DashboardBalances(
				group.Sum(row => row.Type == TransactionType.Income ? row.Amount : -row.Amount),
				group.Sum(row => row.Date < start && (categoryId == null || row.CategoryId == categoryId)
					? (row.Type == TransactionType.Income ? row.Amount : -row.Amount) : 0m)))
			.SingleOrDefaultAsync();

	private static Task<List<DashboardCategoryActivity>> ReadCategoryActivityAsync(IQueryable<Transaction> transactions) =>
		transactions.GroupBy(row => new { row.CategoryId, row.Category.Name })
			.Select(group => new
			{
				group.Key.CategoryId,
				group.Key.Name,
				Expense = group.Sum(row => row.Type == TransactionType.Expense ? row.Amount : 0m),
				HasExpenses = group.Any(row => row.Type == TransactionType.Expense)
			})
			.OrderByDescending(row => row.Expense).ThenBy(row => row.CategoryId)
			.Select(row => new DashboardCategoryActivity(row.CategoryId, row.Name, row.Expense, row.HasExpenses)).ToListAsync();

	private Task<List<DashboardSavingGoal>> ReadGoalsAsync(int workspaceId, DateOnly end) =>
		_context.SavingGoals.AsNoTracking().Where(goal => goal.WorkspaceId == workspaceId)
			// SavedAmount already includes contributions. Exclude contributions dated after the report.
			.Select(goal => new DashboardSavingGoal(goal.TargetAmount,
				goal.SavedAmount - (goal.Contributions.Where(entry => entry.Date > end)
					.Sum(entry => (decimal?)entry.Amount) ?? 0m))).ToListAsync();

	private IQueryable<Budget> MonthlyBudgets(int workspaceId, DateOnly firstMonth, DateOnly end, int? categoryId) =>
		_context.Budgets.AsNoTracking().Where(budget => budget.WorkspaceId == workspaceId &&
			budget.Category.WorkspaceId == workspaceId && budget.Date >= firstMonth && budget.Date <= end &&
			(categoryId == null || budget.CategoryId == categoryId));

	private static Task<int> CountBudgetsOnTrackAsync(IQueryable<Budget> budgets, IQueryable<Transaction> transactions) =>
		budgets.CountAsync(budget => (transactions.Where(row => row.Type == TransactionType.Expense &&
				row.CategoryId == budget.CategoryId && row.Date.Year == budget.Date.Year && row.Date.Month == budget.Date.Month)
			.Sum(row => (decimal?)row.Amount) ?? 0m) <= budget.MonthlyLimit);

	private sealed record DashboardBalances(decimal WorkspaceBalance, decimal Opening);
	private sealed record DashboardDay(DateOnly Date, decimal Income, decimal Expense, int TransactionCount);
	private sealed record DashboardCategoryActivity(int CategoryId, string Name, decimal Expense, bool HasExpenses);
	private sealed record DashboardSavingGoal(decimal TargetAmount, decimal Allocated);

	private static string GetGranularity(DateOnly start, DateOnly end) => (end.DayNumber - start.DayNumber + 1) switch
	{
		<= 31 => "day",
		<= 92 => "week",
		_ => "month"
	};

	private static IReadOnlyList<DashboardPeriod> GroupPeriods(DateOnly start, DateOnly end, string granularity,
		IEnumerable<DashboardDay> days)
	{
		var totalsByDate = days.ToDictionary(day => day.Date.DayNumber);
		var periods = new List<DashboardPeriod>();
		for (var first = start.DayNumber; first <= end.DayNumber;)
		{
			var date = DateOnly.FromDayNumber(first);
			var remainingDays = granularity switch
			{
				"week" => (7 - (int)date.DayOfWeek) % 7,
				"month" => DateTime.DaysInMonth(date.Year, date.Month) - date.Day,
				_ => 0
			};
			var last = Math.Min(first + remainingDays, end.DayNumber);
			decimal income = 0m, expense = 0m;
			// Include empty periods so the chart timeline and running balance stay aligned.
			for (var day = first; day <= last; day++)
			{
				if (totalsByDate.TryGetValue(day, out var total))
				{
					income += total.Income;
					expense += total.Expense;
				}
			}
			periods.Add(new DashboardPeriod(date, DateOnly.FromDayNumber(last), income, expense));
			first = last + 1;
		}
		return periods;
	}
}
