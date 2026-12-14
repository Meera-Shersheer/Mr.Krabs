using System.Data;
using System.Globalization;
using backend.Dtos;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Data.SqlClient;
using Microsoft.AspNetCore.SignalR;
using backend.Models;
using backend.Data;
using backend.Hubs;

namespace backend.Controllers;

[Authorize]
[Route("/api/workspaces/{workspaceId}/budgets")]
[ApiController]
public class BudgetsController : ControllerBase
{
    private readonly AppDbContext _context;
    private readonly UserManager<ApplicationUser> _userManager; 
    private readonly IHubContext<FinancialTrackerHub> _hubContext;
	public BudgetsController(AppDbContext context, UserManager<ApplicationUser> userManager, IHubContext<FinancialTrackerHub> hubContext)
	{
		_context = context;
		_userManager = userManager;
		_hubContext = hubContext;
	}  

    [HttpGet("search")]
    public async Task<IActionResult> Search(int workspaceId, [FromQuery] string? q, [FromQuery] int? categoryId,
        [FromQuery] string? month, [FromQuery] string? startMonth, [FromQuery] string? endMonth,
        [FromQuery] decimal? minLimit, [FromQuery] decimal? maxLimit,
        [FromQuery] decimal? minSpent, [FromQuery] decimal? maxSpent,
        [FromQuery] decimal? minRemainingAmount, [FromQuery] decimal? maxRemainingAmount,
        [FromQuery] string? status, [FromQuery] string sort = "month", [FromQuery] string direction = "desc",
        [FromQuery] int page = 1, [FromQuery] int pageSize = 25)
    {
        var term = q?.Trim();
        if (term?.Length > 100 || categoryId is <= 0 || !SearchValidation.IsValidPage(page, pageSize) ||
            status is not (null or "onTrack" or "overspent") || direction is not ("asc" or "desc") ||
            sort is not ("categoryName" or "month" or "limit" or "spent" or "remainingAmount" or "usagePercentage") ||
            !SearchValidation.IsValidRange(minLimit, maxLimit) || !SearchValidation.IsValidRange(minSpent, maxSpent) ||
            !SearchValidation.IsValidRange(minRemainingAmount, maxRemainingAmount, -SearchValidation.MaxAmount))
            return BadRequest("Invalid budget search filters, sort, direction, page, or page size.");

        if (!TryParseMonth(month, out var exactMonth) ||
            !TryParseMonth(startMonth, out var firstMonth) ||
            !TryParseMonth(endMonth, out var lastMonth) ||
            (exactMonth.HasValue && (firstMonth.HasValue || lastMonth.HasValue)))
            return BadRequest("Use YYYY-MM for months and choose either one month or a valid month range.");

        var currentUser = await _userManager.GetUserAsync(User);
        if (currentUser is null)
            return Unauthorized();

        await using var transaction = await _context.Database.BeginTransactionAsync(IsolationLevel.Serializable);
        if (!await _context.Workspaces.AnyAsync(workspace => workspace.Id == workspaceId))
            return NotFound("Workspace not found.");
        if (!await _context.WorkspaceMembers.AnyAsync(member =>
            member.WorkspaceId == workspaceId && member.UserId == currentUser.Id))
            return Forbid();

        var dateRangeError = SearchValidation.ValidateDateRange(firstMonth, lastMonth);
        if (dateRangeError is not null)
            return BadRequest(dateRangeError);

        var budgets = _context.Budgets.AsNoTracking().Where(budget => budget.WorkspaceId == workspaceId);
        if (await budgets.AnyAsync(budget => budget.Category.WorkspaceId != workspaceId))
            return Conflict("A budget references a category outside this workspace.");
        if (categoryId is int selectedCategory && !await _context.Categories.AnyAsync(category =>
            category.Id == selectedCategory && category.WorkspaceId == workspaceId))
            return BadRequest("The selected category does not belong to this workspace.");

        if (!string.IsNullOrEmpty(term)) budgets = budgets.Where(budget => budget.Category.Name.Contains(term));
        if (categoryId is int categoryFilter) budgets = budgets.Where(budget => budget.CategoryId == categoryFilter);
        if ((exactMonth ?? firstMonth) is DateOnly firstDay) budgets = budgets.Where(budget => budget.Date >= firstDay);
        if ((exactMonth ?? lastMonth) is DateOnly end)
        {
            var lastDay = new DateOnly(end.Year, end.Month, DateTime.DaysInMonth(end.Year, end.Month));
            budgets = budgets.Where(budget => budget.Date <= lastDay);
        }
        if (minLimit is decimal minimumLimit) budgets = budgets.Where(budget => budget.MonthlyLimit >= minimumLimit);
        if (maxLimit is decimal maximumLimit) budgets = budgets.Where(budget => budget.MonthlyLimit <= maximumLimit);

        var spending = BudgetsWithSpending(budgets);
        if (minSpent is decimal minimumSpent) spending = spending.Where(budget => budget.AmountSpent >= minimumSpent);
        if (maxSpent is decimal maximumSpent) spending = spending.Where(budget => budget.AmountSpent <= maximumSpent);
        if (minRemainingAmount is decimal minRemaining)
            spending = spending.Where(budget => budget.RemainingAmount >= minRemaining);
        if (maxRemainingAmount is decimal maxRemaining)
            spending = spending.Where(budget => budget.RemainingAmount <= maxRemaining);
        if (status == "onTrack")
            spending = spending.Where(budget => budget.AmountSpent <= budget.MonthlyLimit);
        if (status == "overspent")
            spending = spending.Where(budget => budget.AmountSpent > budget.MonthlyLimit);

        var query = spending.Select(budget => new
        {
            Budget = budget,
            UsagePercentage = budget.MonthlyLimit > 0m ? 100m * budget.AmountSpent / budget.MonthlyLimit : 0m
        });
        var ordered = (sort, direction) switch
        {
            ("categoryName", "asc") => query.OrderBy(row => row.Budget.CategoryName),
            ("categoryName", "desc") => query.OrderByDescending(row => row.Budget.CategoryName),
            ("month", "asc") => query.OrderBy(row => row.Budget.Date.Year).ThenBy(row => row.Budget.Date.Month),
            ("limit", "asc") => query.OrderBy(row => row.Budget.MonthlyLimit),
            ("limit", "desc") => query.OrderByDescending(row => row.Budget.MonthlyLimit),
            ("spent", "asc") => query.OrderBy(row => row.Budget.AmountSpent),
            ("spent", "desc") => query.OrderByDescending(row => row.Budget.AmountSpent),
            ("remainingAmount", "asc") => query.OrderBy(row => row.Budget.RemainingAmount),
            ("remainingAmount", "desc") => query.OrderByDescending(row => row.Budget.RemainingAmount),
            ("usagePercentage", "asc") => query.OrderBy(row => row.UsagePercentage),
            ("usagePercentage", "desc") => query.OrderByDescending(row => row.UsagePercentage),
            _ => query.OrderByDescending(row => row.Budget.Date.Year).ThenByDescending(row => row.Budget.Date.Month)
        };

        var total = await spending.CountAsync();
        var items = await ordered.ThenBy(row => row.Budget.Id).Skip((page - 1) * pageSize).Take(pageSize)
            .Select(row => new
            {
                row.Budget.Id,
                row.Budget.CategoryId,
                row.Budget.CategoryName,
                row.Budget.Date,
                row.Budget.MonthlyLimit,
                row.Budget.AmountSpent,
                row.Budget.RemainingAmount,
                row.Budget.RowVersion,
                row.UsagePercentage,
                Status = row.Budget.AmountSpent > row.Budget.MonthlyLimit ? "overspent" : "onTrack"
            }).ToListAsync();

        await transaction.CommitAsync();
        return Ok(new { page, pageSize, total, totalPages = SearchValidation.TotalPages(total, pageSize), items });
    }

    private static bool TryParseMonth(string? value, out DateOnly? month)
    {
        month = null;
        if (string.IsNullOrEmpty(value))
            return true;
        if (value.Length != 7 ||
            !DateOnly.TryParseExact(value + "-01", "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var firstDay))
            return false;

        month = firstDay;
        return true;
    }

    private IQueryable<BudgetDto> BudgetsWithSpending(IQueryable<Budget> budgets)
    {
        // List, detail, and search use expenses from the same workspace, category, and month.
        return budgets.Select(budget => new
        {
            Budget = budget,
            AmountSpent = _context.Transactions
                .Where(row => row.WorkspaceId == budget.WorkspaceId &&
                    row.CategoryId == budget.CategoryId && row.Type == TransactionType.Expense &&
                    row.Date.Year == budget.Date.Year && row.Date.Month == budget.Date.Month)
                .Sum(row => row.Amount)
        }).Select(row => new BudgetDto
        {
            Id = row.Budget.Id,
            CategoryId = row.Budget.CategoryId,
            CategoryName = row.Budget.Category.Name,
            Date = row.Budget.Date,
            MonthlyLimit = row.Budget.MonthlyLimit,
            AmountSpent = row.AmountSpent,
            RemainingAmount = row.Budget.MonthlyLimit - row.AmountSpent,
            RowVersion = row.Budget.RowVersion
        });
    }

    // GET /api/workspaces/{workspaceId}/budgets
	[HttpGet]
	public async Task <ActionResult<List <BudgetDto>>> GetAllbBudgets(int workspaceId)
    {
		var currentUser = await _userManager.GetUserAsync(User);
		if (currentUser is null)
			return Unauthorized();
        var workspaceExists = await _context.Workspaces
        .AnyAsync(w => w.Id == workspaceId);
        if (workspaceExists is false)
            return NotFound("Workspace not found.");
        var memberExists = await _context.WorkspaceMembers
            .AnyAsync(member =>
                member.UserId == currentUser.Id &&
                member.WorkspaceId == workspaceId);
        if (memberExists is false)
            return Forbid();
        var budgets = await BudgetsWithSpending(_context.Budgets
            .Where(budget => budget.WorkspaceId == workspaceId)
            .OrderByDescending(budget => budget.Date)).ToListAsync();
        return Ok(budgets);
    }


    // GET /api/workspaces/{workspaceId}/budgets/{id}
	[HttpGet("{id}")]
	public async Task <ActionResult<BudgetDto>> GetBudgetById(int workspaceId, int id)
    {
		var currentUser = await _userManager.GetUserAsync(User);
		if (currentUser is null)
			return Unauthorized();
        var workspaceExists = await _context.Workspaces
        .AnyAsync(w => w.Id == workspaceId);
        if (workspaceExists is false)
            return NotFound("Workspace not found.");
        var memberExists = await _context.WorkspaceMembers
            .AnyAsync(member =>
                member.UserId == currentUser.Id &&
                member.WorkspaceId == workspaceId);
        if (memberExists is false)
            return Forbid();
        var budget = await BudgetsWithSpending(_context.Budgets
            .Where(budget => budget.WorkspaceId == workspaceId && budget.Id == id)).FirstOrDefaultAsync();
        if (budget is null)
            return NotFound("budget not found");
        return Ok(budget);        
    }

    // POST /api/workspaces/{workspaceId}/budgets
    [HttpPost]
	public async Task <ActionResult<BudgetDto>> CreateBudget(int workspaceId, CreateBudgetDto d)
    {
		var currentUser = await _userManager.GetUserAsync(User);
		if (currentUser is null)
			return Unauthorized();
        if (decimal.Round(d.MonthlyLimit, 2) != d.MonthlyLimit)
            return BadRequest("Monthly limit cannot have more than 2 decimal places.");
        var workspaceExists = await _context.Workspaces
        .AnyAsync(w => w.Id == workspaceId);
        if (workspaceExists is false)
            return NotFound("Workspace not found.");
        var memberExists = await _context.WorkspaceMembers
            .AnyAsync(member =>
                member.UserId == currentUser.Id &&
                member.WorkspaceId == workspaceId);
        if (memberExists is false)
            return Forbid();
		var category = await _context.Categories
            .Include(c => c.Workspace)
			.FirstOrDefaultAsync(c =>
				c.Name == d.CategoryName &&
				c.WorkspaceId == workspaceId);
		if (category is null)            
			return NotFound("Category not found.");
        if (d.Date.Day != 1)
            return BadRequest("Day should be 1");   
        DateOnly today = DateOnly.FromDateTime(DateTime.UtcNow);
        if (d.Date < today.AddYears(-50) || d.Date > today.AddYears(50))
            return BadRequest("year out of range");   
        var budget = await _context.Budgets
            .AnyAsync(b =>
                b.WorkspaceId == workspaceId &&
                b.CategoryId == category.Id &&
                b.Date == d.Date);
        if (budget is true)
            return Conflict("Budget already exist for this category and date");
        var newBudget = new Budget
        {
            CategoryId = category.Id,
            MonthlyLimit = d.MonthlyLimit,
            Date = d.Date,
            WorkspaceId = workspaceId,
            CreatedByUserId = currentUser.Id    
        };  
        _context.Budgets.Add(newBudget);
        var actorNotification = new Notification
            {
                RecipientUserId = currentUser.Id,
                ActorUserId = currentUser.Id,
                Msg = $"You created a budget for the category {d.CategoryName} in the workspace {category.Workspace.Name}"                
            };        
        _context.Notifications.Add(actorNotification);           
        var recipientNotifications = await _context.WorkspaceMembers
            .Where(m => m.WorkspaceId == workspaceId
            && m.UserId != currentUser.Id)
            .Select(m => new Notification
            {
                RecipientUserId = m.UserId,
                ActorUserId = currentUser.Id,
                Msg = $"{currentUser.FullName} created a budget for the category {d.CategoryName} in the workspace {category.Workspace.Name}"                      
            })
            .ToListAsync();
        _context.Notifications.AddRange(recipientNotifications);   	        
        try
        {
            await _context.SaveChangesAsync();
        }
        catch (DbUpdateException ex) when (
            ex.InnerException is SqlException sqlEx &&
            (sqlEx.Number == 2601 || sqlEx.Number == 2627))
        {
            return Conflict("A budget already exists for this category and date.");
        }
        await _hubContext.Clients.Group($"workspace_{workspaceId}")
            .SendAsync("BudgetCreated");
        await _hubContext.SendNotificationsUpdatedToUsersAsync(
            recipientNotifications.Select(notification => notification.RecipientUserId)
                .Append(currentUser.Id));
        var amountSpent = await _context.Transactions
                .Where(t => 
                t.WorkspaceId == newBudget.WorkspaceId &&
                t.CategoryId == newBudget.CategoryId &&
                t.Type == TransactionType.Expense &&
                t.Date.Year == newBudget.Date.Year &&
                t.Date.Month == newBudget.Date.Month)
                .SumAsync(t => t.Amount);
        var remainingAmount = newBudget.MonthlyLimit - amountSpent;
        var budgetDto = new BudgetDto
        {
            Id = newBudget.Id,
            CategoryId = newBudget.CategoryId,
            CategoryName = category.Name,
            MonthlyLimit = newBudget.MonthlyLimit,
            Date = newBudget.Date,
            AmountSpent = amountSpent,
            RemainingAmount = remainingAmount,
            RowVersion = newBudget.RowVersion
        };
		return CreatedAtAction(
			nameof(GetBudgetById),
			new {workspaceId = workspaceId, id = budgetDto.Id},
			budgetDto);        
    }


    // PUT /api/workspaces/{workspaceId}/budgets/{id}
    [HttpPut("{id}")]
	public async Task <IActionResult> UpdateBudget(int workspaceId, int id, UpdateBudgetDto d)
    {
		var currentUser = await _userManager.GetUserAsync(User);
		if (currentUser is null)
			return Unauthorized();
        if (decimal.Round(d.MonthlyLimit, 2) != d.MonthlyLimit)
            return BadRequest("Monthly limit cannot have more than 2 decimal places.");
        var workspaceExists = await _context.Workspaces
        .AnyAsync(w => w.Id == workspaceId);
        if (workspaceExists is false)
            return NotFound("Workspace not found.");
        var member = await _context.WorkspaceMembers
            .FirstOrDefaultAsync(member =>
                member.UserId == currentUser.Id &&
                member.WorkspaceId == workspaceId);
        if (member is null)
            return Forbid();
        var budget = await _context.Budgets
            .FirstOrDefaultAsync(b => 
            b.WorkspaceId == workspaceId &&
            b.Id == id);
        if (budget is null)
            return NotFound("budget not found");
        if (!(budget.CreatedByUserId == currentUser.Id || member.Role == WorkspaceRole.Owner)) 
            return Forbid();           
		var category = await _context.Categories
            .Include(c => c.Workspace)
			.FirstOrDefaultAsync(c =>
				c.Name == d.CategoryName &&
				c.WorkspaceId == workspaceId);
		if (category is null)            
			return NotFound("Category not found.");
        if (d.Date.Day != 1)
            return BadRequest("Day should be 1");   
        DateOnly today = DateOnly.FromDateTime(DateTime.UtcNow);
        if (d.Date < today.AddYears(-50) || d.Date > today.AddYears(50))
            return BadRequest("year out of range");   
        var dubBudget = await _context.Budgets
            .AnyAsync(b =>
                b.WorkspaceId == workspaceId &&
                b.CategoryId == category.Id &&
                b.Date == d.Date &&
                b.Id != id);
        if (dubBudget is true)
            return Conflict("Budget already exist for this category and date");
        if (d.RowVersion is null || d.RowVersion.Length != 8)
            return BadRequest("A valid RowVersion is required.");            
        _context.Entry(budget)
            .Property(b => b.RowVersion)
            .OriginalValue = d.RowVersion;
        budget.CategoryId = category.Id;
        budget.MonthlyLimit = d.MonthlyLimit;
        budget.Date = d.Date;
        var actorNotification = new Notification
            {
                RecipientUserId = currentUser.Id,
                ActorUserId = currentUser.Id,
                Msg = $"You updated a budget in the workspace {category.Workspace.Name}"                
            };        
        _context.Notifications.Add(actorNotification);           
        var recipientNotifications = await _context.WorkspaceMembers
            .Where(m => m.WorkspaceId == workspaceId
            && m.UserId != currentUser.Id)
            .Select(m => new Notification
            {
                RecipientUserId = m.UserId,
                ActorUserId = currentUser.Id,
                Msg = $"{currentUser.FullName} updated a budget in the workspace {category.Workspace.Name}"                      
            })
            .ToListAsync();
        _context.Notifications.AddRange(recipientNotifications);           
        try
        {
            await _context.SaveChangesAsync();
        }
        catch (DbUpdateConcurrencyException)
        {
            return Conflict("The budget was modified by another user. Please refresh and try again.");
        }
        catch (DbUpdateException ex) when (
            ex.InnerException is SqlException sqlEx &&
            (sqlEx.Number == 2601 || sqlEx.Number == 2627))
        {
            return Conflict("A budget already exists for this category and date.");
        }    
        await _hubContext.Clients.Group($"workspace_{workspaceId}")
            .SendAsync("BudgetUpdated");
        await _hubContext.SendNotificationsUpdatedToUsersAsync(
            recipientNotifications.Select(notification => notification.RecipientUserId)
                .Append(currentUser.Id));
        return NoContent();        
    }


    // DELETE /api/workspaces/{workspaceId}/budgets/{id}
	[HttpDelete("{id}")]
	public async Task <IActionResult> DeleteBudget(int workspaceId, int id, [FromQuery] byte[]? rowVersion)
    {
		var currentUser = await _userManager.GetUserAsync(User);
		if (currentUser is null)
			return Unauthorized();
        var workspaceExists = await _context.Workspaces
        .AnyAsync(w => w.Id == workspaceId);
        if (workspaceExists is false)
            return NotFound("Workspace not found.");
        var member = await _context.WorkspaceMembers
            .FirstOrDefaultAsync(member =>
                member.UserId == currentUser.Id &&
                member.WorkspaceId == workspaceId);
        if (member is null)
            return Forbid();
        var budget = await _context.Budgets
            .Include(b => b.Workspace)
            .FirstOrDefaultAsync(b => 
            b.WorkspaceId == workspaceId &&
            b.Id == id);
        if (budget is null)
            return NotFound("budget not found");
        if (!(budget.CreatedByUserId == currentUser.Id || member.Role == WorkspaceRole.Owner)) 
            return Forbid(); 
        if (rowVersion is null || rowVersion.Length != 8)
            return BadRequest("A valid RowVersion is required.");    
        _context.Entry(budget)
            .Property(b => b.RowVersion)
            .OriginalValue = rowVersion;              
        _context.Budgets.Remove(budget);
        var actorNotification = new Notification
            {
                RecipientUserId = currentUser.Id,
                ActorUserId = currentUser.Id,
                Msg = $"You deleted a budget in the workspace {budget.Workspace.Name}"                
            };        
        _context.Notifications.Add(actorNotification);           
        var recipientNotifications = await _context.WorkspaceMembers
            .Where(m => m.WorkspaceId == workspaceId
            && m.UserId != currentUser.Id)
            .Select(m => new Notification
            {
                RecipientUserId = m.UserId,
                ActorUserId = currentUser.Id,
                Msg = $"{currentUser.FullName} deleted a budget in the workspace {budget.Workspace.Name}"                      
            })
            .ToListAsync();
        _context.Notifications.AddRange(recipientNotifications);                   
        try
        {
            await _context.SaveChangesAsync();
        }
        catch (DbUpdateConcurrencyException)
        {
            return Conflict("The budget was modified by another user. Please refresh and try again.");
        }
        await _hubContext.Clients.Group($"workspace_{workspaceId}")
            .SendAsync("BudgetDeleted");
        await _hubContext.SendNotificationsUpdatedToUsersAsync(
            recipientNotifications.Select(notification => notification.RecipientUserId)
                .Append(currentUser.Id));
        return NoContent();        
    }
}
