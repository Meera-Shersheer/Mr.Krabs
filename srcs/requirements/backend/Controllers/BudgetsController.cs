using backend.Dtos;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Authorization;
using backend.Models;
using backend.Data;

namespace backend.Controllers;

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
    // [HttpPost]


    // PUT /api/workspaces/{workspaceId}/budgets/{id}
    // [HttpPut("{id}")]


    // DELETE /api/workspaces/{workspaceId}/budgets/{id}
	// [HttpDelete("{id}")]
}
