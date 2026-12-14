using System.Data;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;
using backend.Data;
using backend.Models;
using backend.Dtos;
using backend.Hubs;

namespace backend.Controllers;

[Authorize] 
[Route("api/workspaces/{workspaceId}/saving-goals")]
[ApiController]
public class SavingGoalsController : ControllerBase
{
	private readonly AppDbContext _context;
	private readonly UserManager<ApplicationUser> _userManager;
	private readonly IHubContext<FinancialTrackerHub> _hubContext;

	// IHubContext allows other parts of your application, such as controllers and services, to send messages through a Hub
	// private readonly IHubContext<SavingGoalHub> _hubContext;
	public SavingGoalsController(AppDbContext context, UserManager<ApplicationUser> userManager, IHubContext<FinancialTrackerHub> hubContext)
	{
		_context = context;
		_userManager = userManager;
		_hubContext = hubContext;
	}   

    [HttpGet("search")]
    public async Task<IActionResult> Search(int workspaceId, [FromQuery] string? q, [FromQuery] string? status,
        [FromQuery] decimal? minTargetAmount, [FromQuery] decimal? maxTargetAmount,
        [FromQuery] decimal? minSavedAmount, [FromQuery] decimal? maxSavedAmount,
        [FromQuery] decimal? minRemainingAmount, [FromQuery] decimal? maxRemainingAmount,
        [FromQuery] decimal? minCompletionPercentage, [FromQuery] decimal? maxCompletionPercentage,
        [FromQuery] string sort = "name", [FromQuery] string direction = "asc",
        [FromQuery] int page = 1, [FromQuery] int pageSize = 25)
    {
        var term = q?.Trim();
        if (term?.Length > 100 || !SearchValidation.IsValidPage(page, pageSize) ||
            status is not (null or "active" or "completed") || direction is not ("asc" or "desc") ||
            sort is not ("name" or "targetAmount" or "savedAmount" or "remainingAmount" or "completionPercentage") ||
            !SearchValidation.IsValidRange(minTargetAmount, maxTargetAmount) ||
            !SearchValidation.IsValidRange(minSavedAmount, maxSavedAmount) ||
            !SearchValidation.IsValidRange(minRemainingAmount, maxRemainingAmount) ||
            !SearchValidation.IsValidRange(minCompletionPercentage, maxCompletionPercentage, highest: 100m))
            return BadRequest("Invalid goal search filters, sort, direction, page, or page size.");

        var currentUser = await _userManager.GetUserAsync(User);
        if (currentUser is null)
            return Unauthorized();

        await using var transaction = await _context.Database.BeginTransactionAsync(IsolationLevel.Serializable);
        if (!await _context.Workspaces.AnyAsync(workspace => workspace.Id == workspaceId))
            return NotFound("Workspace not found.");
        if (!await _context.WorkspaceMembers.AnyAsync(member =>
            member.WorkspaceId == workspaceId && member.UserId == currentUser.Id))
            return Forbid();

        var goals = _context.SavingGoals.AsNoTracking().Where(goal => goal.WorkspaceId == workspaceId);
        if (!string.IsNullOrEmpty(term))
            goals = goals.Where(goal => goal.Name.Contains(term));
        if (status == "completed")
            goals = goals.Where(goal => goal.SavedAmount >= goal.TargetAmount);
        if (status == "active")
            goals = goals.Where(goal => goal.SavedAmount < goal.TargetAmount);
        if (minTargetAmount is decimal minTarget) goals = goals.Where(goal => goal.TargetAmount >= minTarget);
        if (maxTargetAmount is decimal maxTarget) goals = goals.Where(goal => goal.TargetAmount <= maxTarget);
        if (minSavedAmount is decimal minSaved) goals = goals.Where(goal => goal.SavedAmount >= minSaved);
        if (maxSavedAmount is decimal maxSaved) goals = goals.Where(goal => goal.SavedAmount <= maxSaved);

        // Contributions already update SavedAmount. Search uses that value and pages the goals.
        var query = goals.Select(goal => new
        {
            Goal = goal,
            RemainingAmount = goal.SavedAmount >= goal.TargetAmount ? 0m : goal.TargetAmount - goal.SavedAmount,
            CompletionPercentage = goal.TargetAmount <= 0m ? 0m
                : goal.SavedAmount >= goal.TargetAmount ? 100m
                : 100m * goal.SavedAmount / goal.TargetAmount
        });
        if (minRemainingAmount is decimal minRemaining)
            query = query.Where(row => row.RemainingAmount >= minRemaining);
        if (maxRemainingAmount is decimal maxRemaining)
            query = query.Where(row => row.RemainingAmount <= maxRemaining);
        if (minCompletionPercentage is decimal minCompleted)
            query = query.Where(row => row.CompletionPercentage >= minCompleted);
        if (maxCompletionPercentage is decimal maxCompleted)
            query = query.Where(row => row.CompletionPercentage <= maxCompleted);

        var ordered = (sort, direction) switch
        {
            ("name", "desc") => query.OrderByDescending(row => row.Goal.Name),
            ("targetAmount", "asc") => query.OrderBy(row => row.Goal.TargetAmount),
            ("targetAmount", "desc") => query.OrderByDescending(row => row.Goal.TargetAmount),
            ("savedAmount", "asc") => query.OrderBy(row => row.Goal.SavedAmount),
            ("savedAmount", "desc") => query.OrderByDescending(row => row.Goal.SavedAmount),
            ("remainingAmount", "asc") => query.OrderBy(row => row.RemainingAmount),
            ("remainingAmount", "desc") => query.OrderByDescending(row => row.RemainingAmount),
            ("completionPercentage", "asc") => query.OrderBy(row => row.CompletionPercentage),
            ("completionPercentage", "desc") => query.OrderByDescending(row => row.CompletionPercentage),
            _ => query.OrderBy(row => row.Goal.Name)
        };

        var total = await query.CountAsync();
        var items = await ordered.ThenBy(row => row.Goal.Id).Skip((page - 1) * pageSize).Take(pageSize)
            .Select(row => new
            {
                row.Goal.Id,
                row.Goal.Name,
                row.Goal.TargetAmount,
                row.Goal.SavedAmount,
                row.Goal.CreatedByUserId,
                row.Goal.RowVersion,
                row.RemainingAmount,
                row.CompletionPercentage,
                Status = row.Goal.SavedAmount >= row.Goal.TargetAmount ? "completed" : "active"
            }).ToListAsync();

        await transaction.CommitAsync();
        return Ok(new { page, pageSize, total, totalPages = SearchValidation.TotalPages(total, pageSize), items });
    }

	// GET api/workspaces/{workspaceId}/saving-goals
    [HttpGet]
	public async Task <ActionResult<List<SavingGoalDto>>> GetAllSavingGoals(int workspaceId)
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
		var savingGoals = await _context.SavingGoals
			.Where(s => s.WorkspaceId == workspaceId)
			.Select(SavingGoalRow => new SavingGoalDto
			{
				Id = SavingGoalRow.Id,
				Name = SavingGoalRow.Name,
				TargetAmount = SavingGoalRow.TargetAmount,
				SavedAmount = SavingGoalRow.SavedAmount,
				CreatedByUserId = SavingGoalRow.CreatedByUserId,
				RowVersion = SavingGoalRow.RowVersion
			})
			.ToListAsync();
		// ToListAsync() returns an empty list if no goals match, which returns 200 OK with []
		return Ok(savingGoals);
	}

	// GET api/workspaces/{workspaceId}/saving-goals/{id}
	[HttpGet("{id}")]
	public async Task <ActionResult<SavingGoalDto>> GetSavingGoalById(int workspaceId, int id)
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
		var savingGoal = await _context.SavingGoals
			.Where(s => 
			s.WorkspaceId == workspaceId
			&& s.Id == id)
			.Select(SavingGoalRow => new SavingGoalDto
			{
				Id = SavingGoalRow.Id,
				Name = SavingGoalRow.Name,
				TargetAmount = SavingGoalRow.TargetAmount,
				SavedAmount = SavingGoalRow.SavedAmount,
				CreatedByUserId = SavingGoalRow.CreatedByUserId,
				RowVersion = SavingGoalRow.RowVersion
			})
			.FirstOrDefaultAsync();	
		if (savingGoal is null)
			return NotFound("saving Goal not found");
		return Ok (savingGoal);			
	}

	// POST api/workspaces/{workspaceId}/saving-goals
	[HttpPost]
	public async Task <ActionResult<SavingGoalDto>> CreateSavingGoal(int workspaceId, CreateSavingGoalDto s)
	{
		var currentUser = await _userManager.GetUserAsync(User);
		if (currentUser is null)
			return Unauthorized();
		if (decimal.Round(s.TargetAmount, 2) != s.TargetAmount)
			return BadRequest("Target amount cannot have more than 2 decimal places.");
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
		var savingGoalExists = await _context.SavingGoals
			.AnyAsync(sg => 
			sg.WorkspaceId == workspaceId
			&& sg.Name == s.Name);	
		if (savingGoalExists is true)
			return Conflict("Saving goal name already exists");   
		var savingGoal = new SavingGoal
		{
			Name = s.Name,
			TargetAmount = s.TargetAmount,
			SavedAmount = 0,
			WorkspaceId = workspaceId,
			CreatedByUserId = currentUser.Id
		};
		_context.SavingGoals.Add(savingGoal);
        var actorNotification = new Notification
            {
                RecipientUserId = currentUser.Id,
                ActorUserId = currentUser.Id,
                Msg = $"You created a saving goal {s.Name} in the workspace {workspace.Name}"                
            };        
        _context.Notifications.Add(actorNotification);           
        var recipientNotifications = await _context.WorkspaceMembers
            .Where(m => m.WorkspaceId == workspaceId
            && m.UserId != currentUser.Id)
            .Select(m => new Notification
            {
                RecipientUserId = m.UserId,
                ActorUserId = currentUser.Id,
                Msg = $"{currentUser.FullName} created a saving goal {s.Name} in the workspace {workspace.Name}"                     
            })
            .ToListAsync();
        _context.Notifications.AddRange(recipientNotifications);   		
		try
		{
			await _context.SaveChangesAsync();
		}
		catch (DbUpdateException ex)
			when (ex.InnerException is Microsoft.Data.SqlClient.SqlException sqlEx
				&& (sqlEx.Number == 2601 || sqlEx.Number == 2627))
		{
			return Conflict("Saving goal name already exists.");
		}
		await _hubContext.Clients.Group($"workspace_{workspaceId}")
			.SendAsync("SavingGoalCreated");
		await _hubContext.SendAdminDashboardChangedToAdminsAsync(_context);
		await _hubContext.SendNotificationsUpdatedToUsersAsync(
			recipientNotifications.Select(notification => notification.RecipientUserId)
				.Append(currentUser.Id));
		var savingGoalDto = new SavingGoalDto
		{
			Id = savingGoal.Id,
			Name = savingGoal.Name,
			TargetAmount = savingGoal.TargetAmount,
			SavedAmount = savingGoal.SavedAmount,
			CreatedByUserId = savingGoal.CreatedByUserId,
			RowVersion = savingGoal.RowVersion		
		};
		return CreatedAtAction(
			nameof(GetSavingGoalById),
			new { workspaceId = workspaceId, id = savingGoalDto.Id },
			savingGoalDto
		);		
	}

	// PUT api/workspaces/{workspaceId}/saving-goals/{id}
	[HttpPut("{id}")]
	public async Task <IActionResult> UpdateSavingGoal(int workspaceId, int id, UpdateSavingGoalDto s)
	{
		var currentUser = await _userManager.GetUserAsync(User);
		if (currentUser is null)
			return Unauthorized();
		if (decimal.Round(s.TargetAmount, 2) != s.TargetAmount)
			return BadRequest("Target amount cannot have more than 2 decimal places.");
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
		var savingGoal = await _context.SavingGoals
			.Include(g => g.Workspace)
			.FirstOrDefaultAsync(g =>
			g.WorkspaceId == workspaceId &&
			g.Id == id);
		if (savingGoal is null)
			return NotFound("saving Goal not found");
		if (!(savingGoal.CreatedByUserId == currentUser.Id || 
			member.Role == WorkspaceRole.Owner))
			return Forbid();
		var savingGoalExists = await _context.SavingGoals
			.AnyAsync(sg => 
			sg.WorkspaceId == workspaceId
			&& sg.Name == s.Name
			&& sg.Id != id);	
		if (savingGoalExists is true)
			return Conflict("Saving goal name already exists");
		if (s.TargetAmount < savingGoal.SavedAmount)
			return BadRequest("Target amount cannot be less than the amount already saved.");
		if (s.RowVersion is null || s.RowVersion.Length != 8)
			return BadRequest("A valid RowVersion is required.");				
		_context.Entry(savingGoal)
			.Property(sg => sg.RowVersion)
			.OriginalValue = s.RowVersion;					   
		savingGoal.Name = s.Name;
		savingGoal.TargetAmount = s.TargetAmount;
        var actorNotification = new Notification
            {
                RecipientUserId = currentUser.Id,
                ActorUserId = currentUser.Id,
                Msg = $"You updated a saving goal in the workspace {savingGoal.Workspace.Name}"                
            };        
        _context.Notifications.Add(actorNotification);           
        var recipientNotifications = await _context.WorkspaceMembers
            .Where(m => m.WorkspaceId == workspaceId
            && m.UserId != currentUser.Id)
            .Select(m => new Notification
            {
                RecipientUserId = m.UserId,
                ActorUserId = currentUser.Id,
                Msg = $"{currentUser.FullName} updated a saving goal in the workspace {savingGoal.Workspace.Name}"                     
            })
            .ToListAsync();
        _context.Notifications.AddRange(recipientNotifications);   			
		try
		{
			await _context.SaveChangesAsync();
		}
		catch (DbUpdateConcurrencyException)
		{
			return Conflict("The saving goal was modified by another request. Please refresh and try again.");
		}
		catch (DbUpdateException ex)
			when (ex.InnerException is Microsoft.Data.SqlClient.SqlException sqlEx
				&& (sqlEx.Number == 2601 || sqlEx.Number == 2627))
		{
			return Conflict("Saving goal name already exists.");
		}	
		await _hubContext.Clients.Group($"workspace_{workspaceId}")
			.SendAsync("SavingGoalUpdated");
		await _hubContext.SendAdminDashboardChangedToAdminsAsync(_context);
		await _hubContext.SendNotificationsUpdatedToUsersAsync(
			recipientNotifications.Select(notification => notification.RecipientUserId)
				.Append(currentUser.Id));
		return NoContent();
	}


	// DELETE api/workspaces/{workspaceId}/saving-goals/{id}
	[HttpDelete("{id}")]
	public async Task <IActionResult> DeleteSavingGoal(int workspaceId, int id, [FromQuery] byte[]? rowVersion)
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
		var savingGoal = await _context.SavingGoals
			.Include(g => g.Workspace)
			.FirstOrDefaultAsync(g =>
			g.WorkspaceId == workspaceId &&
			g.Id == id);
		if (savingGoal is null)
			return NotFound("saving Goal not found");
		if (!(savingGoal.CreatedByUserId == currentUser.Id || 
			member.Role == WorkspaceRole.Owner))
			return Forbid();
        if (rowVersion is null || rowVersion.Length != 8)
            return BadRequest("A valid RowVersion is required.");    			
		_context.Entry(savingGoal)
			.Property(sg => sg.RowVersion)
			.OriginalValue = rowVersion;					   
		_context.SavingGoals.Remove(savingGoal);
        var actorNotification = new Notification
            {
                RecipientUserId = currentUser.Id,
                ActorUserId = currentUser.Id,
                Msg = $"You deleted a saving goal {savingGoal.Name} in the workspace {savingGoal.Workspace.Name}"                
            };        
        _context.Notifications.Add(actorNotification);           
        var recipientNotifications = await _context.WorkspaceMembers
            .Where(m => m.WorkspaceId == workspaceId
            && m.UserId != currentUser.Id)
            .Select(m => new Notification
            {
                RecipientUserId = m.UserId,
                ActorUserId = currentUser.Id,
                Msg = $"{currentUser.FullName} deleted a saving goal {savingGoal.Name} in the workspace {savingGoal.Workspace.Name}"                      
            })
            .ToListAsync();
        _context.Notifications.AddRange(recipientNotifications);   			
        if (!await TrySaveChangesAsync())
            return Conflict( "The saving goal was modified by another request. Please refresh and try again.");	
		await _hubContext.Clients.Group($"workspace_{workspaceId}")
			.SendAsync("SavingGoalDeleted");		
		await _hubContext.SendAdminDashboardChangedToAdminsAsync(_context);
		await _hubContext.SendNotificationsUpdatedToUsersAsync(
			recipientNotifications.Select(notification => notification.RecipientUserId)
				.Append(currentUser.Id));
		return NoContent();
	}


	// Contribution endpoints
	// GET api/workspaces/{workspaceId}/saving-goals/{id}/contributions
	[HttpGet("{id}/contributions")]
	public async Task <ActionResult<List<SavingGoalContributionDto>>> GetAllSavingGoalContributions(int workspaceId, int id)
	{
		var currentUser = await _userManager.GetUserAsync(User);
		if (currentUser is null)
			return Unauthorized();
        var workspaceExists = await _context.Workspaces
            .AnyAsync(w => w.Id == workspaceId);
        if (workspaceExists is false)
            return NotFound("Workspace not found.");
        var member = await _context.WorkspaceMembers
            .AnyAsync(member =>
                member.UserId == currentUser.Id &&
                member.WorkspaceId == workspaceId);
        if (member is false)
            return Forbid();  
		var savingGoal = await _context.SavingGoals
			.AnyAsync(g =>
			g.WorkspaceId == workspaceId &&
			g.Id == id);
		if (savingGoal is false)
			return NotFound("saving Goal not found");		
		var savingGoalContributions = await _context.SavingGoalContributions
			.Where(s => s.SavingGoalId == id)
			.OrderByDescending(s => s.Date)
			.Select(SavingGoalContributionRow => new SavingGoalContributionDto
			{
				Id = SavingGoalContributionRow.Id,
				CreatedByUserId = SavingGoalContributionRow.CreatedByUserId,
				CreatedByUserName = SavingGoalContributionRow.CreatedByUserId == null
					? "Deleted User"
					: SavingGoalContributionRow.CreatedByUser == null
						? string.Empty
						: SavingGoalContributionRow.CreatedByUser.FullName,
				Amount = SavingGoalContributionRow.Amount,
				Date = SavingGoalContributionRow.Date
			})
			.ToListAsync();
		return Ok(savingGoalContributions);
	}

	// POST api/workspaces/{workspaceId}/saving-goals/{id}/contributions
	[HttpPost("{id}/contributions")]
	public async Task <ActionResult<SavingGoalContributionDto>> AddSavingGoalContribution(int workspaceId, int id, ContributeToSavingGoalDto c)
	{
		var currentUser = await _userManager.GetUserAsync(User);
		if (currentUser is null)
			return Unauthorized();
		if (decimal.Round(c.Amount, 2) != c.Amount)
			return BadRequest("Amount cannot have more than 2 decimal places.");
        var workspaceExists = await _context.Workspaces
            .AnyAsync(w => w.Id == workspaceId);
        if (workspaceExists is false)
            return NotFound("Workspace not found.");
        var member = await _context.WorkspaceMembers
            .AnyAsync(member =>
                member.UserId == currentUser.Id &&
                member.WorkspaceId == workspaceId);
        if (member is false)
            return Forbid();  
		var savingGoal = await _context.SavingGoals
			.Include(g => g.Workspace)
			.FirstOrDefaultAsync(g =>
			g.WorkspaceId == workspaceId &&
			g.Id == id);
		if (savingGoal is null)
			return NotFound("saving Goal not found");
		if (c.Amount > savingGoal.TargetAmount - savingGoal.SavedAmount)
			return BadRequest("Contribution exceeds the remaining goal amount.");
		TimeZoneInfo timeZone;
		try
		{
			timeZone = TimeZoneInfo.FindSystemTimeZoneById(c.TimeZoneId);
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
		if (c.Date > localDate)
    		return BadRequest("Contribution date cannot be in the future.");
    	savingGoal.SavedAmount += c.Amount;				
		var savingGoalContribution = new SavingGoalContribution
		{
			CreatedByUserId = currentUser.Id,
			SavingGoalId = savingGoal.Id,
			Amount = c.Amount,
			Date = c.Date
		};
		_context.SavingGoalContributions.Add(savingGoalContribution);
        var actorNotification = new Notification
            {
                RecipientUserId = currentUser.Id,
                ActorUserId = currentUser.Id,
                Msg = $"You contributed to a saving goal {savingGoal.Name} in the workspace {savingGoal.Workspace.Name}"                
            };        
        _context.Notifications.Add(actorNotification);           
        var recipientNotifications = await _context.WorkspaceMembers
            .Where(m => m.WorkspaceId == workspaceId
            && m.UserId != currentUser.Id)
            .Select(m => new Notification
            {
                RecipientUserId = m.UserId,
                ActorUserId = currentUser.Id,
                Msg = $"{currentUser.FullName} contributed to a saving goal {savingGoal.Name} in the workspace {savingGoal.Workspace.Name}"                     
            })
            .ToListAsync();
        _context.Notifications.AddRange(recipientNotifications);   				
        if (!await TrySaveChangesAsync())
            return Conflict( "The saving goal was modified by another request. Please refresh and try again.");	
		await _hubContext.Clients.Group($"workspace_{workspaceId}")
			.SendAsync("SavingGoalContributionAdded");
		await _hubContext.SendAdminDashboardChangedToAdminsAsync(_context);
		await _hubContext.SendNotificationsUpdatedToUsersAsync(
			recipientNotifications.Select(notification => notification.RecipientUserId)
				.Append(currentUser.Id));
		var savingGoalContributionDto = new SavingGoalContributionDto
		{
			Id = savingGoalContribution.Id,
			SavingGoalId = id,
			CreatedByUserId = savingGoalContribution.CreatedByUserId,
			CreatedByUserName = currentUser.FullName,
			Amount = savingGoalContribution.Amount,
			Date = savingGoalContribution.Date
		};	
		return CreatedAtAction(
			nameof(GetAllSavingGoalContributions),
			new { workspaceId = workspaceId, id = id },
			savingGoalContributionDto
		);		
	}

	// DELETE api/workspaces/{workspaceId}/saving-goals/{id}/contributions/{contributionId}
	[HttpDelete("{id}/contributions/{contributionId}")]
	public async Task <IActionResult> DeleteSavingGoalContributionById(int workspaceId, int id, int contributionId)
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
		var savingGoal = await _context.SavingGoals
			.Include(g => g.Workspace)
			.FirstOrDefaultAsync(g =>
			g.WorkspaceId == workspaceId &&
			g.Id == id);
		if (savingGoal is null)
			return NotFound("saving Goal not found");
		var savingGoalContribution = await _context.SavingGoalContributions
			.FirstOrDefaultAsync(c => 
			c.SavingGoal.WorkspaceId == workspaceId &&
			c.SavingGoalId == id &&
			c.Id == contributionId);
		if (savingGoalContribution is null)
			return NotFound("saving Goal Contribution not found");
		if (!(savingGoalContribution.CreatedByUserId == currentUser.Id ||
			member.Role == WorkspaceRole.Owner))
			return Forbid();		
		savingGoal.SavedAmount -= savingGoalContribution.Amount;
		_context.SavingGoalContributions.Remove(savingGoalContribution);
        var actorNotification = new Notification
            {
                RecipientUserId = currentUser.Id,
                ActorUserId = currentUser.Id,
                Msg = $"You deleted a contribution to the saving goal {savingGoal.Name} from the workspace {savingGoal.Workspace.Name}"                   
            };        
        _context.Notifications.Add(actorNotification);           
        var recipientNotifications = await _context.WorkspaceMembers
            .Where(m => m.WorkspaceId == workspaceId
            && m.UserId != currentUser.Id)
            .Select(m => new Notification
            {
                RecipientUserId = m.UserId,
                ActorUserId = currentUser.Id,
                Msg = $"{currentUser.FullName} deleted a contribution to the saving goal {savingGoal.Name} from the workspace {savingGoal.Workspace.Name}"                     
            })
            .ToListAsync();
        _context.Notifications.AddRange(recipientNotifications);  		
        if (!await TrySaveChangesAsync())
            return Conflict( "The saving goal was modified by another request. Please refresh and try again.");		
		await _hubContext.Clients.Group($"workspace_{workspaceId}")
			.SendAsync("SavingGoalContributionDeleted");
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


// Why don't we need RowVersion on the contribution?
// Because deleting the contribution also modifies its parent saving goal.
// The parent's RowVersion protects the operation.
// One important distinction: 
// This works because every contribution deletion also updates SavingGoal.SavedAmount. 
// If you had a contribution deletion endpoint that didn't modify the parent, 
// the parent's RowVersion wouldn't protect that deletion.