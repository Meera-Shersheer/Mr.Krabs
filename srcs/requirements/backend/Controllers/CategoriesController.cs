using System.Data;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Data.SqlClient;
using Microsoft.AspNetCore.SignalR;
using backend.Models;
using backend.Data;
using backend.Dtos;
using backend.Hubs;

namespace backend.Controllers;

[Authorize]
[Route("api/workspaces/{workspaceId}/categories")]
[ApiController]
public class CategoriesController : ControllerBase
{
	private readonly AppDbContext _context;
	private readonly UserManager<ApplicationUser> _userManager;
	private readonly IHubContext<FinancialTrackerHub> _hubContext;
	public CategoriesController(AppDbContext context, UserManager<ApplicationUser> userManager, IHubContext<FinancialTrackerHub> hubContext)
	{
		_context = context;
		_userManager = userManager;
		_hubContext = hubContext;
	}

    [HttpGet("search")]
    public async Task<IActionResult> Search(int workspaceId, [FromQuery] string? q,
        [FromQuery] bool? used, [FromQuery] string sort = "name",
        [FromQuery] string direction = "asc", [FromQuery] int page = 1, [FromQuery] int pageSize = 25)
    {
        var term = q?.Trim();
        if (term?.Length > 100 || !SearchValidation.IsValidPage(page, pageSize) ||
            sort is not ("name" or "transactionCount") || direction is not ("asc" or "desc"))
            return BadRequest("Invalid search keyword, sort, direction, page, or page size.");

        var currentUser = await _userManager.GetUserAsync(User);
        if (currentUser is null)
            return Unauthorized();

        // Keep membership, the result count, and the page in the same database read.
        await using var transaction = await _context.Database.BeginTransactionAsync(IsolationLevel.Serializable);
        if (!await _context.Workspaces.AnyAsync(workspace => workspace.Id == workspaceId))
            return NotFound("Workspace not found.");
        if (!await _context.WorkspaceMembers.AnyAsync(member =>
            member.WorkspaceId == workspaceId && member.UserId == currentUser.Id))
            return Forbid();

        var categories = _context.Categories.AsNoTracking().Where(category => category.WorkspaceId == workspaceId);
        if (!string.IsNullOrEmpty(term))
            categories = categories.Where(category => category.Name.Contains(term));

        if (used is bool isUsed)
        {
            // Either reference in this workspace can mark the category as used.
            categories = categories.Where(category =>
                (category.Transactions.Any(row => row.WorkspaceId == workspaceId) ||
                 category.Budgets.Any(row => row.WorkspaceId == workspaceId)) == isUsed);
        }

        // A transaction in another workspace must never affect the transaction count.
        var query = categories.Select(category => new
        {
            Category = category,
            TransactionCount = category.Transactions.Count(row => row.WorkspaceId == workspaceId)
        });

        var ordered = (sort, direction) switch
        {
            ("name", "desc") => query.OrderByDescending(row => row.Category.Name),
            ("transactionCount", "asc") => query.OrderBy(row => row.TransactionCount),
            ("transactionCount", "desc") => query.OrderByDescending(row => row.TransactionCount),
            _ => query.OrderBy(row => row.Category.Name)
        };

        var total = await query.CountAsync();
        var items = await ordered.ThenBy(row => row.Category.Id).Skip((page - 1) * pageSize).Take(pageSize)
            .Select(row => new
            {
                row.Category.Id,
                row.Category.Name,
                row.Category.WorkspaceId,
                row.Category.CreatedByUserId,
                row.Category.RowVersion,
                row.TransactionCount
            }).ToListAsync();

        await transaction.CommitAsync();
        return Ok(new { page, pageSize, total, totalPages = SearchValidation.TotalPages(total, pageSize), items });
    }

    // the member of the workspace can get all the categories
    // GET /api/workspaces/{workspaceId}/categories
    [HttpGet]
	public async Task <ActionResult<List <CategoryDto>>> GetAllCategories(int workspaceId)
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
        var categories = await _context.Categories
            .Where(c => c.WorkspaceId == workspaceId)
            .Select(categoryRow => new CategoryDto
            {
                Id = categoryRow.Id,
                WorkspaceId = categoryRow.WorkspaceId,
                CreatedByUserId = categoryRow.CreatedByUserId,
                Name = categoryRow.Name,
                RowVersion = categoryRow.RowVersion
            })
            .ToListAsync();
        return Ok(categories);
    }

    // // GET /api/workspaces/{workspaceId}/categories/{id}
    [HttpGet("{id}")]
	public async Task <ActionResult<CategoryDto>> GetCategoryById(int workspaceId, int id)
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
            .Where(c => c.WorkspaceId == workspaceId
            && c.Id == id)
            .Select(categoryRow => new CategoryDto
            {
                Id = categoryRow.Id,
                WorkspaceId = categoryRow.WorkspaceId,
                CreatedByUserId = categoryRow.CreatedByUserId,
                Name = categoryRow.Name,
                RowVersion = categoryRow.RowVersion
            })
            .FirstOrDefaultAsync();
        if (category is null)
            return NotFound("Category not found.");
        return Ok(category);
    }

	// POST /api/workspaces/{workspaceId}/categories
	[HttpPost]
	public async Task <ActionResult<CategoryDto>> CreateCategory(int workspaceId, CreateCategoryDto c)
    {
        var currentUser = await _userManager.GetUserAsync(User);
        if (currentUser is null)
            return Unauthorized();
        var workspace = await _context.Workspaces
        .FirstOrDefaultAsync(w => w.Id == workspaceId);
        if (workspace is null)
            return NotFound("Workspace not found.");
        var memberExists = await _context.WorkspaceMembers
            .AnyAsync(member =>
                member.UserId == currentUser.Id &&
                member.WorkspaceId == workspaceId);
        if (memberExists is false)
            return Forbid();
        var categoryExists = await _context.Categories
            .AnyAsync(e =>
                e.WorkspaceId == workspaceId &&
                e.Name == c.Name);
        if (categoryExists is true )
            return Conflict("Category already exists.");
        var category = new Category
        {
            WorkspaceId = workspaceId,
            CreatedByUserId = currentUser.Id,
            Name = c.Name
        };
        _context.Categories.Add(category);
        var actorNotification = new Notification
            {
                RecipientUserId = currentUser.Id,
                ActorUserId = currentUser.Id,
                Msg = $"You created a category {c.Name} in the workspace {workspace.Name}"
            };
        _context.Notifications.Add(actorNotification);
        var recipientNotifications = await _context.WorkspaceMembers
            .Where(m => m.WorkspaceId == workspaceId
            && m.UserId != currentUser.Id)
            .Select(m => new Notification
            {
                RecipientUserId = m.UserId,
                ActorUserId = currentUser.Id,
                Msg = $"{currentUser.FullName} created a category {c.Name} in the workspace {workspace.Name}"
            })
            .ToListAsync();
        _context.Notifications.AddRange(recipientNotifications);
        try
        {
            await _context.SaveChangesAsync();
        }
        catch (DbUpdateException ex)
            when (ex.InnerException is SqlException sqlException &&
                (sqlException.Number == 2601 ||
                sqlException.Number == 2627))
        {
            return Conflict("Category already exists.");
        }
        await _hubContext.Clients.Group($"workspace_{workspaceId}")
            .SendAsync("CategoryCreated");
        await _hubContext.SendAdminDashboardChangedToAdminsAsync(_context);
        await _hubContext.SendNotificationsUpdatedToUsersAsync(
            recipientNotifications.Select(notification => notification.RecipientUserId)
                .Append(currentUser.Id));
        var categoryDto = new CategoryDto
        {
            Id = category.Id,
            WorkspaceId = category.WorkspaceId,
            CreatedByUserId = category.CreatedByUserId,
            Name = category.Name,
            RowVersion = category.RowVersion
        };
		return CreatedAtAction(
			nameof(GetCategoryById),
			new {workspaceId = workspaceId, id = category.Id},
			categoryDto);
    }

	// PUT /api/workspaces/{workspaceId}/categories/{id}
	[HttpPut("{id}")]
	public async Task <IActionResult> UpdateCategory(int workspaceId, int id, UpdateCategoryDto c)
    {
        var currentUser = await _userManager.GetUserAsync(User);
        if (currentUser is null)
            return Unauthorized();
        var workspace = await _context.Workspaces
        .FirstOrDefaultAsync(w => w.Id == workspaceId);
        if (workspace is null)
            return NotFound("Workspace not found.");
        var memberExists = await _context.WorkspaceMembers
            .AnyAsync(member =>
                member.UserId == currentUser.Id &&
                member.WorkspaceId == workspaceId);
        if (memberExists is false)
            return Forbid();
        var category = await _context.Categories
            .FirstOrDefaultAsync(c =>
                c.Id == id &&
                c.WorkspaceId == workspaceId);
        if (category is null)
            return NotFound("Category not found.");
        var isCreator = category.CreatedByUserId == currentUser.Id;
        var isOwner = await _context.WorkspaceMembers
            .AnyAsync(m =>
                m.WorkspaceId == workspaceId &&
                m.UserId == currentUser.Id &&
                m.Role == WorkspaceRole.Owner);
        if (!isCreator && !isOwner)
            return Forbid();
        var categoryExists = await _context.Categories
            .AnyAsync(existing =>
                existing.WorkspaceId == workspaceId &&
                existing.Name == c.Name &&
                existing.Id != id);
        if (categoryExists)
            return Conflict("Category already exists.");
        if (c.RowVersion is null || c.RowVersion.Length != 8)
            return BadRequest("Invalid category RowVersion.");
        _context.Entry(category)
            .Property(c => c.RowVersion)
            .OriginalValue = c.RowVersion;
        string oldName = category.Name;
        category.Name = c.Name;
        var actorNotification = new Notification
            {
                RecipientUserId = currentUser.Id,
                ActorUserId = currentUser.Id,
                Msg = $"You updated a category name from {oldName} to {c.Name} in the workspace {workspace.Name}"
            };
        _context.Notifications.Add(actorNotification);
        var recipientNotifications = await _context.WorkspaceMembers
            .Where(m => m.WorkspaceId == workspaceId
            && m.UserId != currentUser.Id)
            .Select(m => new Notification
            {
                RecipientUserId = m.UserId,
                ActorUserId = currentUser.Id,
                Msg = $"{currentUser.FullName} updated a category name from {oldName} to {c.Name} in the workspace {workspace.Name}"
            })
            .ToListAsync();
        _context.Notifications.AddRange(recipientNotifications);
        if (!await TrySaveChangesAsync())
            return Conflict("This category was modified by another request.");
        await _hubContext.Clients.Group($"workspace_{workspaceId}")
            .SendAsync("CategoryUpdated");
        await _hubContext.SendAdminDashboardChangedToAdminsAsync(_context);
        await _hubContext.SendNotificationsUpdatedToUsersAsync(
            recipientNotifications.Select(notification => notification.RecipientUserId)
                .Append(currentUser.Id));
        return NoContent();
    }

	// // DELETE /api/workspaces/{workspaceId}/categories/{id}
	[HttpDelete("{id}")]
	public async Task <IActionResult> DeleteCategory(int workspaceId, int id, [FromQuery] byte[]? rowVersion)
    {
        var currentUser = await _userManager.GetUserAsync(User);
        if (currentUser is null)
            return Unauthorized();
	    await using var transaction = await _context.Database.BeginTransactionAsync(
	        IsolationLevel.Serializable, HttpContext.RequestAborted);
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
                c.Id == id &&
                c.WorkspaceId == workspaceId);
        if (category is null)
            return NotFound("Category not found.");
        var isCreator = category.CreatedByUserId == currentUser.Id;
        var isOwner = await _context.WorkspaceMembers
            .AnyAsync(m =>
                m.WorkspaceId == workspaceId &&
                m.UserId == currentUser.Id &&
                m.Role == WorkspaceRole.Owner);
        if (!isCreator && !isOwner)
            return Forbid();
        var hasTransactions = await _context.Transactions
            .AnyAsync(t => t.CategoryId == id);
        var hasBudgets = await _context.Budgets
            .AnyAsync(b => b.CategoryId == id);
        if (hasTransactions || hasBudgets)
            return Conflict("Cannot delete a category associated with transactions or budgets.");
        if (rowVersion is null || rowVersion.Length != 8)
            return BadRequest("Invalid category RowVersion.");
        _context.Entry(category)
            .Property(c => c.RowVersion)
            .OriginalValue = rowVersion;
        _context.Categories.Remove(category);
        var actorNotification = new Notification
            {
                RecipientUserId = currentUser.Id,
                ActorUserId = currentUser.Id,
                Msg = $"You deleted a category {category.Name} from the workspace {category.Workspace.Name}"
            };
        _context.Notifications.Add(actorNotification);
        var recipientNotifications = await _context.WorkspaceMembers
            .Where(m => m.WorkspaceId == workspaceId
            && m.UserId != currentUser.Id)
            .Select(m => new Notification
            {
                RecipientUserId = m.UserId,
                ActorUserId = currentUser.Id,
                Msg = $"{currentUser.FullName} deleted a category {category.Name} from the workspace {category.Workspace.Name}"
            })
            .ToListAsync();
        _context.Notifications.AddRange(recipientNotifications);
        try
        {
            await _context.SaveChangesAsync(HttpContext.RequestAborted);
            await transaction.CommitAsync(HttpContext.RequestAborted);
        }
        catch (DbUpdateConcurrencyException)
        {
            return Conflict("This category was modified by another request.");
        }
        catch (DbUpdateException exception) when (
            exception.GetBaseException() is SqlException { Number: 547 })
        {
            return Conflict("Cannot delete a category associated with transactions or budgets.");
        }
        await _hubContext.Clients.Group($"workspace_{workspaceId}")
            .SendAsync("CategoryDeleted");
        await _hubContext.SendAdminDashboardChangedToAdminsAsync(_context);
        await _hubContext.SendNotificationsUpdatedToUsersAsync(
            recipientNotifications.Select(notification => notification.RecipientUserId)
                .Append(currentUser.Id));
        return NoContent();
    }
    private async Task<bool> TrySaveChangesAsync()
    {
        try
        {
            await _context.SaveChangesAsync();
            return true;
        }
        catch (DbUpdateConcurrencyException)
        {
            return false;
        }
    }
}
