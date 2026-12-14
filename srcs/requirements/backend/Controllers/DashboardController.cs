using System.Data;
using System.Globalization;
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

	public DashboardController(AppDbContext context, UserManager<ApplicationUser> userManager)
	{
		_context = context;
		_userManager = userManager;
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

	[HttpGet("report")]
	[ProducesResponseType(typeof(DashboardReportDto), StatusCodes.Status200OK, "application/json")]
	[ProducesResponseType(typeof(FileContentResult), StatusCodes.Status200OK, "text/csv")]
	[ProducesResponseType(typeof(FileContentResult), StatusCodes.Status200OK, "application/pdf")]
	public async Task<IActionResult> GetReport(int workspaceId, [FromQuery] DateOnly? startDate,
		[FromQuery] DateOnly? endDate, [FromQuery] int? categoryId,
		[FromQuery] string format = "json", [FromQuery] string? timeZone = null)
	{
		var dateRangeError = SearchValidation.ValidateDateRange(startDate, endDate, required: true);
		if (dateRangeError is not null)
			return BadRequest(dateRangeError);

		var start = startDate!.Value;
		var end = endDate!.Value;
		if (end.DayNumber - start.DayNumber > 3660)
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
		var summary = new DashboardSummary(income, expense, balances?.WorkspaceBalance ?? 0m,
			goals.Sum(goal => goal.Allocated));
		var charts = new DashboardCharts(periods, runningBalance, spending);
		var report = new DashboardReportDto(start, end, categoryId, granularity, summary, charts, insights, categoryOptions);

		Response.Headers.CacheControl = "no-store";
		if (format == "csv")
			return File(DashboardReportFiles.WriteCsv(report, selectedCategoryName), "text/csv; charset=utf-8", "dashboard-report.csv");
		if (format == "pdf")
			return File(DashboardReportFiles.WritePdf(report, selectedCategoryName, timeZone),
				"application/pdf",
				$"dashboard-report-{start.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)}-" +
				$"{end.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)}.pdf");

		return Ok(report);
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
