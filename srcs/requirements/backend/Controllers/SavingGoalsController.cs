using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;
using backend.Data;
using backend.Models;
using backend.Dtos;
// using backend.Hubs;

namespace backend.Controllers;

[Authorize] 
[Route("api/workspaces/{workspaceId}/saving-goals")]
[ApiController]
public class SavingGoalsController : ControllerBase
{
	private readonly AppDbContext _context;
	private readonly UserManager<ApplicationUser> _userManager;

	// IHubContext allows other parts of your application, such as controllers and services, to send messages through a Hub
	// private readonly IHubContext<SavingGoalHub> _hubContext;
	public SavingGoalsController(AppDbContext context, UserManager<ApplicationUser> userManager) //, IHubContext<SavingGoalHub> hubContext)
	{
		_context = context;
		_userManager = userManager;
		// _hubContext = hubContext;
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
				IsOwner = SavingGoalRow.CreatedByUserId == currentUser.Id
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
				IsOwner = SavingGoalRow.CreatedByUserId == currentUser.Id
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
		await _context.SaveChangesAsync();		
		var savingGoalDto = new SavingGoalDto
		{
			Id = savingGoal.Id,
			Name = savingGoal.Name,
			TargetAmount = savingGoal.TargetAmount,
			SavedAmount = savingGoal.SavedAmount,
			IsOwner = true			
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
		savingGoal.Name = s.Name;
		savingGoal.TargetAmount = s.TargetAmount;
		await _context.SaveChangesAsync();
		// // Notify all connections in this saving goal's group.
		// await _hubContext.Clients
		// 	.Group($"savinggoal_{id}")
		// 	.SendAsync("SavingGoalUpdated");			
		return NoContent();
	}


	// DELETE api/workspaces/{workspaceId}/saving-goals/{id}
	[HttpDelete("{id}")]
	public async Task <IActionResult> DeleteSavingGoal(int workspaceId, int id)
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
			.FirstOrDefaultAsync(g =>
			g.WorkspaceId == workspaceId &&
			g.Id == id);
		if (savingGoal is null)
			return NotFound("saving Goal not found");
		if (!(savingGoal.CreatedByUserId == currentUser.Id || 
			member.Role == WorkspaceRole.Owner))
			return Forbid();
		 _context.SavingGoals.Remove(savingGoal);
		await _context.SaveChangesAsync();
		// // Notify all connections in this saving goal's group.
		// await _hubContext.Clients
		// 	.Group($"savinggoal_{id}")
		// 	.SendAsync("SavingGoalDeleted");		
		return NoContent();
	}


	// Members endpoints
	// GET /api/savinggoals/{id}/members
	[HttpGet("{id}/members")]
	public async Task <ActionResult<List<SavingGoalMemberDto>>> GetAllSavingGoalMembers(int id)
	{
		var currentUser = await _userManager.GetUserAsync(User);
		if (currentUser is null)
			return Unauthorized();
		var SavingGoalMembers = await _context.UserSavingGoals
			.Where(s => s.SavingGoalId == id
			&& s.SavingGoal.UserSavingGoals.Any(u => u.ApplicationUserId == currentUser.Id))
			.Select(UserSavingGoalRow => new SavingGoalMemberDto
			{
				UserId = UserSavingGoalRow.ApplicationUserId,
				Name = UserSavingGoalRow.ApplicationUser.FullName,
				Email = UserSavingGoalRow.ApplicationUser.Email,
				IsOwner = UserSavingGoalRow.SavingGoal.OwnerId == UserSavingGoalRow.ApplicationUserId
			})
			.ToListAsync();
			return Ok(SavingGoalMembers);
	}


	// POST /api/savinggoals/{id}/members
	[HttpPost("{id}/members")]
	public async Task <ActionResult<SavingGoalMemberDto>> AddSavingGoalMember(int id, AddSavingGoalMemberDto a)
	{
		var currentUser = await _userManager.GetUserAsync(User);
		if (currentUser is null)
			return Unauthorized();
		var savingGoal = await _context.SavingGoals
			.FirstOrDefaultAsync(s => s.Id == id && s.OwnerId == currentUser.Id);
		if (savingGoal is null)
			return NotFound();
		var savingGoalMember = await _userManager.FindByEmailAsync(a.Email);
		if (savingGoalMember is null)
			return NotFound("User is not registered.");	
		if (savingGoalMember.Id == currentUser.Id)
			return BadRequest("You are already the owner.");
		var alreadyMember = await _context.UserSavingGoals
			.AnyAsync(usg => usg.SavingGoalId == id
				&& usg.ApplicationUserId == savingGoalMember.Id);
		if (alreadyMember)
			return BadRequest("User is already a member.");			
		var member = new UserSavingGoal
		{
			ApplicationUserId = savingGoalMember.Id,
			ApplicationUser = savingGoalMember,
			SavingGoalId = id,
			SavingGoal = savingGoal
		};
		await _context.UserSavingGoals.AddAsync(member);
		await _context.SaveChangesAsync();				
		var memberDto = new SavingGoalMemberDto
		{
			UserId = savingGoalMember.Id,
			Name = savingGoalMember.FullName,
			Email = savingGoalMember.Email,
			IsOwner = false
		};
		// // Notify all connections in this saving goal's group.
		// await _hubContext.Clients
		// 	.Group($"savinggoal_{id}")
		// 	.SendAsync("MemberAdded", memberDto);			
		return CreatedAtAction(
			nameof(GetAllSavingGoalMembers),
			new { id = id },
			memberDto
		);			
	}

	// DELETE /api/savinggoals/{id}/members/{userId}
	[HttpDelete("{id}/members/{userId}")]
	public async Task <IActionResult> DeleteSavingGoalMemberById(int id, string userId)
	{
		var currentUser = await _userManager.GetUserAsync(User);
		if (currentUser is null)
			return Unauthorized();
		var savingGoalMember = await _context.UserSavingGoals
			.FirstOrDefaultAsync(s => s.SavingGoalId == id
			&& s.SavingGoal.OwnerId == currentUser.Id
			&& s.ApplicationUserId == userId
			&& s.ApplicationUserId != currentUser.Id);
		// consider more specified error messages
		if (savingGoalMember is null)
			return NotFound();
		 _context.UserSavingGoals.Remove(savingGoalMember);
		await _context.SaveChangesAsync();		
		// Notify all connections in this saving goal's group.
		await _hubContext.Clients
			.Group($"savinggoal_{id}")
			.SendAsync("MemberRemoved");
		// check managing connection lifetimes and users with multiple connections(different browsers)
		return NoContent();
	}


	// Contribution endpoints
	// GET /api/savinggoals/{id}/contributions
	[HttpGet("{id}/contributions")]
	public async Task <ActionResult<List<SavingGoalContributionDto>>> GetAllSavingGoalContributions(int id)
	{
		var currentUser = await _userManager.GetUserAsync(User);
		if (currentUser is null)
			return Unauthorized();
		var savingGoal = await _context.SavingGoals
		.AnyAsync(s => s.Id == id 
			&& s.UserSavingGoals.Any(usg => usg.ApplicationUserId == currentUser.Id));
		if (savingGoal is false)
			return NotFound();			
		var savingGoalContributions = await _context.SavingGoalContributions
			.Where(s => s.SavingGoalId == id)
			.OrderByDescending(s => s.Date)
			.Select(SavingGoalContributionRow => new SavingGoalContributionDto
			{
				Id = SavingGoalContributionRow.Id,
				UserId = SavingGoalContributionRow.ApplicationUserId,
				ContributorName = SavingGoalContributionRow.ApplicationUser.FullName,
				Amount = SavingGoalContributionRow.Amount,
				Date = SavingGoalContributionRow.Date
			})
			.ToListAsync();
		return Ok(savingGoalContributions);
	}

	// POST /api/savinggoals/{id}/contributions
	[HttpPost("{id}/contributions")]
	public async Task <ActionResult<SavingGoalContributionDto>> AddSavingGoalContribution(int id, ContributeToSavingGoalDto c)
	{
		var currentUser = await _userManager.GetUserAsync(User);
		if (currentUser is null)
			return Unauthorized();
		var savingGoal = await _context.SavingGoals
		.FirstOrDefaultAsync(s => s.Id == id 
			&& s.UserSavingGoals.Any(usg => usg.ApplicationUserId == currentUser.Id));
		if (savingGoal is null)
			return NotFound();	
		if (c.Amount > savingGoal.TargetAmount - savingGoal.SavedAmount)
			return BadRequest("Contribution exceeds the remaining goal amount.");	
    	savingGoal.SavedAmount += c.Amount;				
		var savingGoalContribution = new SavingGoalContribution
		{
			ApplicationUserId = currentUser.Id,
			ApplicationUser = currentUser,
			SavingGoalId = savingGoal.Id,
			SavingGoal = savingGoal,
			Amount = c.Amount,
			Date = DateOnly.FromDateTime(DateTime.UtcNow)
		};
		await _context.SavingGoalContributions.AddAsync(savingGoalContribution);
		try
		{
			await _context.SaveChangesAsync();
		}
		catch (DbUpdateConcurrencyException)
		{
			return Conflict(
				"The saving goal was modified by another request. Please refresh and try again."
			);
		}			
		var savingGoalContributionDto = new SavingGoalContributionDto
		{
			Id = savingGoalContribution.Id,
			UserId = savingGoalContribution.ApplicationUserId,
			ContributorName = savingGoalContribution.ApplicationUser.FullName,
			Amount = savingGoalContribution.Amount,
			Date = savingGoalContribution.Date
		};
		// Notify all connections in this saving goal's group.
		await _hubContext.Clients
			.Group($"savinggoal_{id}")
			.SendAsync("ContributionAdded", savingGoalContributionDto);		
		return CreatedAtAction(
			nameof(GetAllSavingGoalContributions),
			new { id = id },
			savingGoalContributionDto
		);		
	}

	// DELETE /api/savinggoals/{id}/contributions/{contributionId}
	[HttpDelete("{id}/contributions/{contributionId}")]
	public async Task <IActionResult> DeleteSavingGoalContributionById(int id, int contributionId)
	{
		var currentUser = await _userManager.GetUserAsync(User);
		if (currentUser is null)
			return Unauthorized();
		var savingGoal = await _context.SavingGoals
		.FirstOrDefaultAsync(s => s.Id == id 
			&& s.UserSavingGoals.Any(usg => usg.ApplicationUserId == currentUser.Id));
		if (savingGoal is null)
			return NotFound();	
		var savingGoalContribution = await _context.SavingGoalContributions
		.FirstOrDefaultAsync(s => s.ApplicationUserId == currentUser.Id
		&& s.SavingGoalId == savingGoal.Id
		&& s.Id == contributionId);
		if (savingGoalContribution is null)
			return NotFound();		
		savingGoal.SavedAmount -= savingGoalContribution.Amount;
		_context.SavingGoalContributions.Remove(savingGoalContribution);
		await _context.SaveChangesAsync();			
		// Notify all connections in this saving goal's group.
		await _hubContext.Clients
			.Group($"savinggoal_{id}")
			.SendAsync("ContributionDeleted");				
		return NoContent();
	}
 
}


