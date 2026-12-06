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
        var budgets = await _context.Budgets
            .Where(b => b.WorkspaceId == workspaceId)            
            .OrderByDescending(t => t.Date)
            .Select(b => new BudgetDto
            {
                Id = b.Id,
                CategoryId = b.CategoryId,
                CategoryName = b.Category.Name,
                MonthlyLimit = b.MonthlyLimit,
                Date = b.Date,
                AmountSpent = _context.Transactions
                    .Where(t => 
                    t.WorkspaceId == b.WorkspaceId &&
                    t.CategoryId == b.CategoryId &&
                    t.Type == TransactionType.Expense &&
                    t.Date.Year == b.Date.Year &&
                    t.Date.Month == b.Date.Month)
                    .Sum(t => t.Amount),
                RemainingAmount = b.MonthlyLimit -
                    _context.Transactions
                        .Where(t => 
                        t.WorkspaceId == b.WorkspaceId &&
                        t.CategoryId == b.CategoryId &&
                        t.Type == TransactionType.Expense &&
                        t.Date.Year == b.Date.Year &&
                        t.Date.Month == b.Date.Month)
                        .Sum(t => t.Amount),
                RowVersion = b.RowVersion        
            }).ToListAsync();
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
        var budget = await _context.Budgets
            .Where(b => b.WorkspaceId == workspaceId &&
            b.Id == id)            
            .Select(b => new BudgetDto
            {
                Id = b.Id,
                CategoryId = b.CategoryId,
                CategoryName = b.Category.Name,
                MonthlyLimit = b.MonthlyLimit,
                Date = b.Date,
                AmountSpent = _context.Transactions
                    .Where(t => 
                    t.WorkspaceId == b.WorkspaceId &&
                    t.CategoryId == b.CategoryId &&
                    t.Type == TransactionType.Expense &&
                    t.Date.Year == b.Date.Year &&
                    t.Date.Month == b.Date.Month)
                    .Sum(t => t.Amount),
                RemainingAmount = b.MonthlyLimit -
                    _context.Transactions
                        .Where(t => 
                        t.WorkspaceId == b.WorkspaceId &&
                        t.CategoryId == b.CategoryId &&
                        t.Type == TransactionType.Expense &&
                        t.Date.Year == b.Date.Year &&
                        t.Date.Month == b.Date.Month)
                        .Sum(t => t.Amount),
                RowVersion = b.RowVersion
            }).FirstOrDefaultAsync();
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
