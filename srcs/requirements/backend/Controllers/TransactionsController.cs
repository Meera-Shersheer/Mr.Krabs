using backend.Dtos;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;
using backend.Models;
using backend.Data;
using backend.Hubs;

namespace backend.Controllers;

// public ClaimsPrincipal User { get; } is defined in ControllerBase
// The type, ClaimsPrincipal, represents the identity and claims associated with the current HTTP request.
// ControllerBase.User refers to HttpContext.User


[Authorize] // ensures the endpoint requires authentication, so if User is not authenticated the response is 401 Unauthorized
[Route("api/workspaces/{workspaceId}/transactions")]
[ApiController]
public class TransactionsController : ControllerBase
{
	private readonly AppDbContext _context;
	private readonly UserManager<ApplicationUser> _userManager;
	private readonly IHubContext<FinancialTrackerHub> _hubContext;


	// AppDbContext gives you access to database entities, 
	// while UserManager<ApplicationUser> provides Identity-specific operations for managing users.
	public TransactionsController(AppDbContext context, UserManager<ApplicationUser> userManager, IHubContext<FinancialTrackerHub> hubContext)
	{
		_context = context;
		_userManager = userManager;
		_hubContext = hubContext;
	}

    // /api/workspaces/{workspaceId}/transactions
	[HttpGet]
	// async : lets the method use await
	// Task<ActionResult<List<TransactionDto>>> : the asynchronous operation that will eventually produce that action result.
	public async Task <ActionResult<List <TransactionDto>>> GetAllTransactions(int workspaceId)
	{
		// GetUserAsync() uses the authenticated user's identity to retrieve the corresponding CreatedByUserentity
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
		var transactions = await _context.Transactions 
			.Where(TransactionRow => TransactionRow.WorkspaceId == workspaceId)
            .OrderByDescending(t => t.Date)
			.Select(TransactionRow => new TransactionDto // Select() takes a function describing what to do with each item.
			{
				Id = TransactionRow.Id,
				Name = TransactionRow.Name,
				Amount = TransactionRow.Amount,
				Date = TransactionRow.Date,
				Type = TransactionRow.Type,
                WorkspaceId = TransactionRow.WorkspaceId,
				CategoryId = TransactionRow.CategoryId,
				CategoryName = TransactionRow.Category.Name,
                CreatedByUserId = TransactionRow.CreatedByUserId,
				RowVersion = TransactionRow.RowVersion

			}).ToListAsync();
		// ok method creates and returns OkObjectResult containing transactions
		return Ok(transactions);
		// ASP.NET Core then processes that result and serializes the data into JSON
	}

    // /api/workspaces/{workspaceId}/transactions/{id}
	[HttpGet("{id}")]
	public async Task <ActionResult<TransactionDto>> GetTransactionById(int workspaceId, int id)
	{
		// GetUserAsync() uses the authenticated user's identity to retrieve the corresponding CreatedByUserentity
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
        var transaction = await _context.Transactions
            .Where(t => t.WorkspaceId == workspaceId && t.Id == id)
            .Select(t => new TransactionDto
            {
                Id = t.Id,
                Name = t.Name,
                Amount = t.Amount,
                Date = t.Date,
                Type = t.Type,
                WorkspaceId = t.WorkspaceId,
                CategoryId = t.CategoryId,
                CategoryName = t.Category.Name,
                CreatedByUserId = t.CreatedByUserId,
				RowVersion  = t.RowVersion 
            })
            .FirstOrDefaultAsync();
        if (transaction is null)
			return NotFound("Transaction not found");
        return Ok(transaction);
	}

	// /api/workspaces/{workspaceId}/transactions
	[HttpPost]
	public async Task <ActionResult<TransactionDto>> CreateTransaction(int workspaceId, CreateTransactionDto t)
	{
		var currentUser = await _userManager.GetUserAsync(User);
		if (currentUser is null)
			return Unauthorized();
		if (decimal.Round(t.Amount, 2) != t.Amount)
			return BadRequest("Amount cannot have more than 2 decimal places.");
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
				c.Name == t.CategoryName &&
				c.WorkspaceId == workspaceId);
		if (category is null)
			return NotFound("Category not found.");
		TimeZoneInfo timeZone;
		try
		{
			timeZone = TimeZoneInfo.FindSystemTimeZoneById(t.TimeZoneId);
		}
		catch (TimeZoneNotFoundException)
		{
			return BadRequest("Invalid timezone.");
		}
		catch (InvalidTimeZoneException)
		{
			return BadRequest("Invalid timezone.");
		}
		var localDate = DateOnly.FromDateTime(
			TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, timeZone));
		if (t.Date > localDate)
			return BadRequest("Transaction date cannot be in the future.");	
		var transaction = new Transaction
		{
			Name = t.Name,
			Amount = t.Amount,
			Date = t.Date,
			Type = t.Type,
			WorkspaceId = workspaceId,
			CategoryId = category.Id,
			CreatedByUserId = currentUser.Id	
		};
		_context.Transactions.Add(transaction);
        var actorNotification = new Notification
            {
                RecipientUserId = currentUser.Id,
                ActorUserId = currentUser.Id,
                Msg = $"You created a transaction in the workspace {category.Workspace.Name}"                
            };        
        _context.Notifications.Add(actorNotification);           
        var recipientNotifications = await _context.WorkspaceMembers
            .Where(m => m.WorkspaceId == workspaceId
            && m.UserId != currentUser.Id)
            .Select(m => new Notification
            {
                RecipientUserId = m.UserId,
                ActorUserId = currentUser.Id,
                Msg = $"{currentUser.FullName} created a transaction in the workspace {category.Workspace.Name}"                     
            })
            .ToListAsync();
        _context.Notifications.AddRange(recipientNotifications);      		
		await _context.SaveChangesAsync();
		await _hubContext.Clients.Group($"workspace_{workspaceId}")
			.SendAsync("TransactionCreated");
		await _hubContext.SendNotificationsUpdatedToUsersAsync(
			recipientNotifications.Select(notification => notification.RecipientUserId)
				.Append(currentUser.Id));
		var transactionDto = new TransactionDto
		{
			Id = transaction.Id,
			Name = transaction.Name,
			Amount = transaction.Amount,
			Date = transaction.Date,
			Type = transaction.Type,
			WorkspaceId = transaction.WorkspaceId,
			CategoryId = transaction.CategoryId,
			CategoryName = category.Name,
			CreatedByUserId = transaction.CreatedByUserId,
			RowVersion = transaction.RowVersion 			
		};
		return CreatedAtAction(
			nameof(GetTransactionById),
			new {workspaceId = workspaceId, id = transactionDto.Id},
			transactionDto);		
	}

	// /api/workspaces/{workspaceId}/transactions/{id}
	[HttpPut("{id}")]
	public async Task <IActionResult> UpdateTransaction(int workspaceId, int id, UpdateTransactionDto d)
	{
		var currentUser = await _userManager.GetUserAsync(User);
		if (currentUser is null)
			return Unauthorized();
		if (decimal.Round(d.Amount, 2) != d.Amount)
			return BadRequest("Amount cannot have more than 2 decimal places.");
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
		var TransactionRow = await _context.Transactions
		.FirstOrDefaultAsync(t => 
			t.Id == id &&
			t.WorkspaceId == workspaceId);
		if (TransactionRow is null)
			return NotFound("Transaction not found");
        var isCreator = TransactionRow.CreatedByUserId == currentUser.Id;
        var isOwner = await _context.WorkspaceMembers
            .AnyAsync(m =>
                m.WorkspaceId == workspaceId &&
                m.UserId == currentUser.Id &&
                m.Role == WorkspaceRole.Owner);
        if (!isCreator && !isOwner)
            return Forbid();
		TimeZoneInfo timeZone;
		try
		{
			timeZone = TimeZoneInfo.FindSystemTimeZoneById(d.TimeZoneId);
		}
		catch (TimeZoneNotFoundException)
		{
			return BadRequest("Invalid timezone.");
		}
		catch (InvalidTimeZoneException)
		{
			return BadRequest("Invalid timezone.");
		}
		var localDate = DateOnly.FromDateTime(
			TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, timeZone));
		if (d.Date > localDate)
			return BadRequest("Transaction date cannot be in the future.");	
		if (d.RowVersion is null || d.RowVersion.Length != 8)
			return BadRequest("Invalid transaction RowVersion.");	
		_context.Entry(TransactionRow)
			.Property(t => t.RowVersion)
			.OriginalValue = d.RowVersion;					
		TransactionRow.Name = d.Name;
		TransactionRow.CategoryId = category.Id;
		TransactionRow.Amount = d.Amount;
		TransactionRow.Date = d.Date;
		TransactionRow.Type = d.Type;
        var actorNotification = new Notification
            {
                RecipientUserId = currentUser.Id,
                ActorUserId = currentUser.Id,
                Msg = $"You updated a transaction in the workspace {category.Workspace.Name}"                
            };        
        _context.Notifications.Add(actorNotification);           
        var recipientNotifications = await _context.WorkspaceMembers
            .Where(m => m.WorkspaceId == workspaceId
            && m.UserId != currentUser.Id)
            .Select(m => new Notification
            {
                RecipientUserId = m.UserId,
                ActorUserId = currentUser.Id,
                Msg = $"{currentUser.FullName} updated a transaction in the workspace {category.Workspace.Name}"                     
            })
            .ToListAsync();
        _context.Notifications.AddRange(recipientNotifications);
		if (!await TrySaveChangesAsync())
			return Conflict("This transaction was modified by another request.");
		await _hubContext.Clients.Group($"workspace_{workspaceId}")
			.SendAsync("TransactionUpdated");
		await _hubContext.SendNotificationsUpdatedToUsersAsync(
			recipientNotifications.Select(notification => notification.RecipientUserId)
				.Append(currentUser.Id));
		return NoContent();
	}

	// /api/workspaces/{workspaceId}/transactions/{id}
	[HttpDelete("{id}")]
	public async Task <IActionResult> DeleteTransaction(int workspaceId, int id, [FromQuery] byte[]? rowVersion)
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
		var TransactionRow = await _context.Transactions
		.Include(t => t.Workspace)
		.FirstOrDefaultAsync(t => 
			t.Id == id &&
			t.WorkspaceId == workspaceId);
		if (TransactionRow is null)
			return NotFound("Transaction not found");
        var isCreator = TransactionRow.CreatedByUserId == currentUser.Id;
        var isOwner = await _context.WorkspaceMembers
            .AnyAsync(m =>
                m.WorkspaceId == workspaceId &&
                m.UserId == currentUser.Id &&
                m.Role == WorkspaceRole.Owner);
        if (!isCreator && !isOwner)
            return Forbid();
		if (rowVersion is null || rowVersion.Length != 8)
			return BadRequest("Invalid transaction RowVersion.");			
		_context.Entry(TransactionRow)
			.Property(t => t.RowVersion)
			.OriginalValue = rowVersion;
		_context.Transactions.Remove(TransactionRow);
        var actorNotification = new Notification
            {
                RecipientUserId = currentUser.Id,
                ActorUserId = currentUser.Id,
                Msg = $"You deleted a transaction in the workspace {TransactionRow.Workspace.Name}"                
            };        
        _context.Notifications.Add(actorNotification);           
        var recipientNotifications = await _context.WorkspaceMembers
            .Where(m => m.WorkspaceId == workspaceId
            && m.UserId != currentUser.Id)
            .Select(m => new Notification
            {
                RecipientUserId = m.UserId,
                ActorUserId = currentUser.Id,
                Msg = $"{currentUser.FullName} deleted a transaction in the workspace {TransactionRow.Workspace.Name}"                     
            })
            .ToListAsync();
        _context.Notifications.AddRange(recipientNotifications);   		
		if (!await TrySaveChangesAsync())
			return Conflict("This transaction was modified by another request.");
		await _hubContext.Clients.Group($"workspace_{workspaceId}")
			.SendAsync("TransactionDeleted");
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



// Does the successful response return data?
// - Yes → usually ActionResult<T>.
// - No → usually IActionResult.


// Does the method perform asynchronous work?
// - Yes → wrap the return type in Task<...>.
// - No → use the regular return type.

// Situation												Typical response
// No authentication credentials provided					401 Unauthorized
// Invalid or expired bearer token							401 Unauthorized
// Authenticated, but lacking required permission or role	403 Forbidden
// Authenticated and authorized								The endpoint executes

// Where()					Builds a filtered query
// Select()					Builds a projected query
// OrderBy()				Builds a sorted query
// FirstOrDefaultAsync()	Executes the query and retrieves one result
// ToListAsync()			Executes the query and retrieves a list