using backend.Dtos;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Authorization;
using backend.Models;
using backend.Data;
using Microsoft.AspNetCore.Authorization.Infrastructure;

namespace backend.Controllers;

[Authorize]
[Route("/api/workspaces/{workspaceId}/budgets")]
[ApiController]
public class BudgetsController : ControllerBase
{
    private readonly AppDbContext _context;
    private readonly UserManager<ApplicationUser> _userManager; 

	public BudgetsController(AppDbContext context, UserManager<ApplicationUser> userManager)
	{
		_context = context;
		_userManager = userManager;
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
                CategoryId = b.CategoryId,
                CategoryName = b.Category.Name,
                MonthlyLimit = b.MonthlyLimit,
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
                        .Sum(t => t.Amount)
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
                CategoryId = b.CategoryId,
                CategoryName = b.Category.Name,
                MonthlyLimit = b.MonthlyLimit,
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
                        .Sum(t => t.Amount)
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
        await _context.SaveChangesAsync();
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
            AmountSpent = amountSpent,
            RemainingAmount = remainingAmount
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
        budget.CategoryId = category.Id;
        budget.MonthlyLimit = d.MonthlyLimit;
        budget.Date = d.Date;
        await _context.SaveChangesAsync();
        return NoContent();        
    }


    // DELETE /api/workspaces/{workspaceId}/budgets/{id}
	[HttpDelete("{id}")]
	public async Task <IActionResult> DeleteBudget(int workspaceId, int id)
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
            .FirstOrDefaultAsync(b => 
            b.WorkspaceId == workspaceId &&
            b.Id == id);
        if (budget is null)
            return NotFound("budget not found");
        if (!(budget.CreatedByUserId == currentUser.Id || member.Role == WorkspaceRole.Owner)) 
            return Forbid();           
        _context.Budgets.Remove(budget);
        await _context.SaveChangesAsync();
        return NoContent();        
    }
}
