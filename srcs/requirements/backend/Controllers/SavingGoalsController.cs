// using Microsoft.AspNetCore.Mvc;
// using Microsoft.EntityFrameworkCore;
// using Microsoft.AspNetCore.Identity;
// using Microsoft.AspNetCore.Authorization;
// using Microsoft.AspNetCore.SignalR;
// using backend.Data;
// using backend.Models;
// using backend.Dtos;
// using backend.Hubs;

// namespace backend.Controllers;

// [Authorize] 
// [Route("api/[controller]")]
// [ApiController]
// public class SavingGoalsController : ControllerBase
// {
// 	private readonly AppDbContext _context;
// 	private readonly UserManager<ApplicationUser> _userManager;

// 	// IHubContext allows other parts of your application, such as controllers and services, to send messages through a Hub
// 	private readonly IHubContext<SavingGoalHub> _hubContext;
// 	public SavingGoalsController(AppDbContext context, UserManager<ApplicationUser> userManager, IHubContext<SavingGoalHub> hubContext)
// 	{
// 		_context = context;
// 		_userManager = userManager;
// 		_hubContext = hubContext;
// 	}   

// 	// GET /api/savinggoals
//     [HttpGet]
// 	public async Task <ActionResult<List<SavingGoalDto>>> GetAllSavingGoals()
// 	{
// 		var currentUser = await _userManager.GetUserAsync(User);
// 		if (currentUser is null)
// 			return Unauthorized();
// 		var savingGoals = await _context.SavingGoals
// 			.Where(s => s.UserSavingGoals.Any(usg => usg.ApplicationUserId == currentUser.Id))
// 			.Select(SavingGoalRow => new SavingGoalDto
// 			{
// 				Id = SavingGoalRow.Id,
// 				Name = SavingGoalRow.Name,
// 				TargetAmount = SavingGoalRow.TargetAmount,
// 				SavedAmount = SavingGoalRow.SavedAmount,
// 				IsShared = SavingGoalRow.IsShared,
// 				IsOwner = SavingGoalRow.OwnerId == currentUser.Id
// 			})
// 			.ToListAsync();
// 		// ToListAsync() returns an empty list if no goals match, which returns 200 OK with []
// 		return Ok(savingGoals);
// 	}

// 	// GET /api/savinggoals/{id}
// 	[HttpGet("{id}")]
// 	public async Task <ActionResult<SavingGoalDto>> GetSavingGoalById(int id)
// 	{
// 		var currentUser = await _userManager.GetUserAsync(User);
// 		if (currentUser is null)
// 			return Unauthorized();
// 		var savingGoal = await _context.SavingGoals
// 			.Where(s => s.UserSavingGoals.Any(usg => usg.ApplicationUserId == currentUser.Id)
// 			&& s.Id == id)
// 			.Select(SavingGoalRow => new SavingGoalDto
// 			{
// 				Id = SavingGoalRow.Id,
// 				Name = SavingGoalRow.Name,
// 				TargetAmount = SavingGoalRow.TargetAmount,
// 				SavedAmount = SavingGoalRow.SavedAmount,
// 				IsShared = SavingGoalRow.IsShared,
// 				IsOwner = SavingGoalRow.OwnerId == currentUser.Id
// 			})
// 			.FirstOrDefaultAsync();	
// 		if (savingGoal is null)
// 			return NotFound();
// 		return Ok (savingGoal);			
// 	}

// 	// POST /api/savinggoals
// 	[HttpPost]
// 	public async Task <ActionResult<SavingGoalDto>> CreateSavingGoal(CreateSavingGoalDto s)
// 	{
// 		var currentUser = await _userManager.GetUserAsync(User);
// 		if (currentUser is null)
// 			return Unauthorized();
// 		var savingGoal = new SavingGoal
// 		{
// 			Name = s.Name,
// 			TargetAmount = s.TargetAmount,
// 			SavedAmount = 0,
// 			IsShared = s.IsShared,
// 			OwnerId = currentUser.Id,
// 			Owner = currentUser
// 		};
// 		var userSavingGoal = new UserSavingGoal
// 		{
// 			ApplicationUserId = currentUser.Id,
// 			ApplicationUser = currentUser,
// 			SavingGoal = savingGoal
// 		};
// 		await _context.SavingGoals.AddAsync(savingGoal);
// 		await _context.UserSavingGoals.AddAsync(userSavingGoal);
// 		await _context.SaveChangesAsync();		
// 		var savingGoalDto = new SavingGoalDto
// 		{
// 			Id = savingGoal.Id,
// 			Name = savingGoal.Name,
// 			TargetAmount = savingGoal.TargetAmount,
// 			SavedAmount = savingGoal.SavedAmount,
// 			IsShared = savingGoal.IsShared,
// 			IsOwner = true			
// 		};
// 		return CreatedAtAction(
// 			nameof(GetSavingGoalById),
// 			new { id = savingGoalDto.Id },
// 			savingGoalDto
// 		);		
// 	}

// 	// PUT /api/savinggoals/{id}
// 	[HttpPut("{id}")]
// 	public async Task <IActionResult> UpdateSavingGoal(int id, UpdateSavingGoalDto s)
// 	{
// 		var currentUser = await _userManager.GetUserAsync(User);
// 		if (currentUser is null)
// 			return Unauthorized();	
// 		var savingGoal = await _context.SavingGoals
// 			.FirstOrDefaultAsync(g => g.OwnerId == currentUser.Id && g.Id == id);
// 		if (savingGoal is null)
// 			return NotFound();
// 		savingGoal.Name = s.Name;
// 		savingGoal.TargetAmount = s.TargetAmount;
// 		await _context.SaveChangesAsync();
// 		// Notify all connections in this saving goal's group.
// 		await _hubContext.Clients
// 			.Group($"savinggoal_{id}")
// 			.SendAsync("SavingGoalUpdated");			
// 		return NoContent();
// 	}


// 	// DELETE /api/savinggoals/{id}
// 	[HttpDelete("{id}")]
// 	public async Task <IActionResult> DeleteSavingGoal(int id)
// 	{
// 		var currentUser = await _userManager.GetUserAsync(User);
// 		if (currentUser is null)
// 			return Unauthorized();	
// 		var savingGoal = await _context.SavingGoals
// 			.FirstOrDefaultAsync(g => g.OwnerId == currentUser.Id && g.Id == id);
// 		if (savingGoal is null)
// 			return NotFound();
// 		 _context.SavingGoals.Remove(savingGoal);
// 		await _context.SaveChangesAsync();
// 		// Notify all connections in this saving goal's group.
// 		await _hubContext.Clients
// 			.Group($"savinggoal_{id}")
// 			.SendAsync("SavingGoalDeleted");		
// 		return NoContent();
// 	}


// 	// Members endpoints
// 	// GET /api/savinggoals/{id}/members
// 	[HttpGet("{id}/members")]
// 	public async Task <ActionResult<List<SavingGoalMemberDto>>> GetAllSavingGoalMembers(int id)
// 	{
// 		var currentUser = await _userManager.GetUserAsync(User);
// 		if (currentUser is null)
// 			return Unauthorized();
// 		var SavingGoalMembers = await _context.UserSavingGoals
// 			.Where(s => s.SavingGoalId == id
// 			&& s.SavingGoal.UserSavingGoals.Any(u => u.ApplicationUserId == currentUser.Id))
// 			.Select(UserSavingGoalRow => new SavingGoalMemberDto
// 			{
// 				UserId = UserSavingGoalRow.ApplicationUserId,
// 				Name = UserSavingGoalRow.ApplicationUser.FullName,
// 				Email = UserSavingGoalRow.ApplicationUser.Email,
// 				IsOwner = UserSavingGoalRow.SavingGoal.OwnerId == UserSavingGoalRow.ApplicationUserId
// 			})
// 			.ToListAsync();
// 			return Ok(SavingGoalMembers);
// 	}


// 	// POST /api/savinggoals/{id}/members
// 	[HttpPost("{id}/members")]
// 	public async Task <ActionResult<SavingGoalMemberDto>> AddSavingGoalMember(int id, AddSavingGoalMemberDto a)
// 	{
// 		var currentUser = await _userManager.GetUserAsync(User);
// 		if (currentUser is null)
// 			return Unauthorized();
// 		var savingGoal = await _context.SavingGoals
// 			.FirstOrDefaultAsync(s => s.Id == id && s.OwnerId == currentUser.Id);
// 		if (savingGoal is null)
// 			return NotFound();
// 		var savingGoalMember = await _userManager.FindByEmailAsync(a.Email);
// 		if (savingGoalMember is null)
// 			return NotFound("User is not registered.");	
// 		if (savingGoalMember.Id == currentUser.Id)
// 			return BadRequest("You are already the owner.");
// 		var alreadyMember = await _context.UserSavingGoals
// 			.AnyAsync(usg => usg.SavingGoalId == id
// 				&& usg.ApplicationUserId == savingGoalMember.Id);
// 		if (alreadyMember)
// 			return BadRequest("User is already a member.");			
// 		var member = new UserSavingGoal
// 		{
// 			ApplicationUserId = savingGoalMember.Id,
// 			ApplicationUser = savingGoalMember,
// 			SavingGoalId = id,
// 			SavingGoal = savingGoal
// 		};
// 		await _context.UserSavingGoals.AddAsync(member);
// 		await _context.SaveChangesAsync();				
// 		var memberDto = new SavingGoalMemberDto
// 		{
// 			UserId = savingGoalMember.Id,
// 			Name = savingGoalMember.FullName,
// 			Email = savingGoalMember.Email,
// 			IsOwner = false
// 		};
// 		// Notify all connections in this saving goal's group.
// 		await _hubContext.Clients
// 			.Group($"savinggoal_{id}")
// 			.SendAsync("MemberAdded", memberDto);			
// 		return CreatedAtAction(
// 			nameof(GetAllSavingGoalMembers),
// 			new { id = id },
// 			memberDto
// 		);			
// 	}

// 	// DELETE /api/savinggoals/{id}/members/{userId}
// 	[HttpDelete("{id}/members/{userId}")]
// 	public async Task <IActionResult> DeleteSavingGoalMemberById(int id, string userId)
// 	{
// 		var currentUser = await _userManager.GetUserAsync(User);
// 		if (currentUser is null)
// 			return Unauthorized();
// 		var savingGoalMember = await _context.UserSavingGoals
// 			.FirstOrDefaultAsync(s => s.SavingGoalId == id
// 			&& s.SavingGoal.OwnerId == currentUser.Id
// 			&& s.ApplicationUserId == userId
// 			&& s.ApplicationUserId != currentUser.Id);
// 		// consider more specified error messages
// 		if (savingGoalMember is null)
// 			return NotFound();
// 		 _context.UserSavingGoals.Remove(savingGoalMember);
// 		await _context.SaveChangesAsync();		
// 		// Notify all connections in this saving goal's group.
// 		await _hubContext.Clients
// 			.Group($"savinggoal_{id}")
// 			.SendAsync("MemberRemoved");
// 		// check managing connection lifetimes and users with multiple connections(different browsers)
// 		return NoContent();
// 	}


// 	// Contribution endpoints
// 	// GET /api/savinggoals/{id}/contributions
// 	[HttpGet("{id}/contributions")]
// 	public async Task <ActionResult<List<SavingGoalContributionDto>>> GetAllSavingGoalContributions(int id)
// 	{
// 		var currentUser = await _userManager.GetUserAsync(User);
// 		if (currentUser is null)
// 			return Unauthorized();
// 		var savingGoal = await _context.SavingGoals
// 		.AnyAsync(s => s.Id == id 
// 			&& s.UserSavingGoals.Any(usg => usg.ApplicationUserId == currentUser.Id));
// 		if (savingGoal is false)
// 			return NotFound();			
// 		var savingGoalContributions = await _context.SavingGoalContributions
// 			.Where(s => s.SavingGoalId == id)
// 			.OrderByDescending(s => s.Date)
// 			.Select(SavingGoalContributionRow => new SavingGoalContributionDto
// 			{
// 				Id = SavingGoalContributionRow.Id,
// 				UserId = SavingGoalContributionRow.ApplicationUserId,
// 				ContributorName = SavingGoalContributionRow.ApplicationUser.FullName,
// 				Amount = SavingGoalContributionRow.Amount,
// 				Date = SavingGoalContributionRow.Date
// 			})
// 			.ToListAsync();
// 		return Ok(savingGoalContributions);
// 	}

// 	// POST /api/savinggoals/{id}/contributions
// 	[HttpPost("{id}/contributions")]
// 	public async Task <ActionResult<SavingGoalContributionDto>> AddSavingGoalContribution(int id, ContributeToSavingGoalDto c)
// 	{
// 		var currentUser = await _userManager.GetUserAsync(User);
// 		if (currentUser is null)
// 			return Unauthorized();
// 		var savingGoal = await _context.SavingGoals
// 		.FirstOrDefaultAsync(s => s.Id == id 
// 			&& s.UserSavingGoals.Any(usg => usg.ApplicationUserId == currentUser.Id));
// 		if (savingGoal is null)
// 			return NotFound();	
// 		if (c.Amount > savingGoal.TargetAmount - savingGoal.SavedAmount)
// 			return BadRequest("Contribution exceeds the remaining goal amount.");	
//     	savingGoal.SavedAmount += c.Amount;				
// 		var savingGoalContribution = new SavingGoalContribution
// 		{
// 			ApplicationUserId = currentUser.Id,
// 			ApplicationUser = currentUser,
// 			SavingGoalId = savingGoal.Id,
// 			SavingGoal = savingGoal,
// 			Amount = c.Amount,
// 			Date = DateOnly.FromDateTime(DateTime.UtcNow)
// 		};
// 		await _context.SavingGoalContributions.AddAsync(savingGoalContribution);
// 		try
// 		{
// 			await _context.SaveChangesAsync();
// 		}
// 		catch (DbUpdateConcurrencyException)
// 		{
// 			return Conflict(
// 				"The saving goal was modified by another request. Please refresh and try again."
// 			);
// 		}			
// 		var savingGoalContributionDto = new SavingGoalContributionDto
// 		{
// 			Id = savingGoalContribution.Id,
// 			UserId = savingGoalContribution.ApplicationUserId,
// 			ContributorName = savingGoalContribution.ApplicationUser.FullName,
// 			Amount = savingGoalContribution.Amount,
// 			Date = savingGoalContribution.Date
// 		};
// 		// Notify all connections in this saving goal's group.
// 		await _hubContext.Clients
// 			.Group($"savinggoal_{id}")
// 			.SendAsync("ContributionAdded", savingGoalContributionDto);		
// 		return CreatedAtAction(
// 			nameof(GetAllSavingGoalContributions),
// 			new { id = id },
// 			savingGoalContributionDto
// 		);		
// 	}

// 	// DELETE /api/savinggoals/{id}/contributions/{contributionId}
// 	[HttpDelete("{id}/contributions/{contributionId}")]
// 	public async Task <IActionResult> DeleteSavingGoalContributionById(int id, int contributionId)
// 	{
// 		var currentUser = await _userManager.GetUserAsync(User);
// 		if (currentUser is null)
// 			return Unauthorized();
// 		var savingGoal = await _context.SavingGoals
// 		.FirstOrDefaultAsync(s => s.Id == id 
// 			&& s.UserSavingGoals.Any(usg => usg.ApplicationUserId == currentUser.Id));
// 		if (savingGoal is null)
// 			return NotFound();	
// 		var savingGoalContribution = await _context.SavingGoalContributions
// 		.FirstOrDefaultAsync(s => s.ApplicationUserId == currentUser.Id
// 		&& s.SavingGoalId == savingGoal.Id
// 		&& s.Id == contributionId);
// 		if (savingGoalContribution is null)
// 			return NotFound();		
// 		savingGoal.SavedAmount -= savingGoalContribution.Amount;
// 		_context.SavingGoalContributions.Remove(savingGoalContribution);
// 		await _context.SaveChangesAsync();			
// 		// Notify all connections in this saving goal's group.
// 		await _hubContext.Clients
// 			.Group($"savinggoal_{id}")
// 			.SendAsync("ContributionDeleted");				
// 		return NoContent();
// 	}
 
// }


// // to be implemented
// // POST /api/savinggoals/{id}/invitations						Inviter
// // GET /api/savinggoals/invitations/received					    Invitee
// // GET /api/savinggoals/{id}/invitations/sent					Inviter
// // POST /api/savinggoals/invitations/{invitationId}/accept		Invitee
// // POST /api/savinggoals/invitations/{invitationId}/decline		Invitee
// // DELETE /api/savinggoals/invitations/{invitationId}/sent		Inviter (cancel)