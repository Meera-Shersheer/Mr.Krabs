using backend.Dtos;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Authorization;
using backend.Models;
using backend.Data;

namespace backend.Controllers;

[Authorize] 
[Route("api/[controller]")]
[ApiController]
public class SavingGoalsController : ControllerBase
{
	private readonly AppDbContext _context;
	private readonly UserManager<ApplicationUser> _userManager;
	public SavingGoalsController(AppDbContext context, UserManager<ApplicationUser> userManager)
	{
		_context = context;
		_userManager = userManager;
	}   

	// GET /api/savinggoals
    [HttpGet]
	public async Task <ActionResult<List<SavingGoalDto>>> GetAllSavingGoals()
	{
		var currentUser = await _userManager.GetUserAsync(User);
		if (currentUser is null)
			return Unauthorized();
		var savingGoals = await _context.SavingGoals
			.Where(s => s.UserSavingGoals.Any(usg => usg.ApplicationUserId == currentUser.Id))
			.Select(SavingGoalRow => new SavingGoalDto
			{
				Id = SavingGoalRow.Id,
				Name = SavingGoalRow.Name,
				TargetAmount = SavingGoalRow.TargetAmount,
				SavedAmount = SavingGoalRow.SavedAmount,
				IsShared = SavingGoalRow.IsShared,
				IsOwner = SavingGoalRow.OwnerId == currentUser.Id
			})
			.ToListAsync();
		// ToListAsync() returns an empty list if no goals match, which returns 200 OK with []
		return Ok(savingGoals);
	}

	// GET /api/savinggoals/{id}
	[HttpGet("{id}")]
	public async Task <ActionResult<SavingGoalDto>> GetSavingGoalById(int id)
	{
		var currentUser = await _userManager.GetUserAsync(User);
		if (currentUser is null)
			return Unauthorized();
		var savingGoal = await _context.SavingGoals
			.Where(s => s.UserSavingGoals.Any(usg => usg.ApplicationUserId == currentUser.Id)
			&& s.Id == id)
			.Select(SavingGoalRow => new SavingGoalDto
			{
				Id = SavingGoalRow.Id,
				Name = SavingGoalRow.Name,
				TargetAmount = SavingGoalRow.TargetAmount,
				SavedAmount = SavingGoalRow.SavedAmount,
				IsShared = SavingGoalRow.IsShared,
				IsOwner = SavingGoalRow.OwnerId == currentUser.Id
			})
			.FirstOrDefaultAsync();	
		if (savingGoal is null)
			return NotFound();
		return Ok (savingGoal);			
	}

	// POST /api/savinggoals
	[HttpPost]
	public async Task <ActionResult<SavingGoalDto>> CreateSavingGoal(CreateSavingGoalDto s)
	{
		var currentUser = await _userManager.GetUserAsync(User);
		if (currentUser is null)
			return Unauthorized();
		var savingGoal = new SavingGoal
		{
			Name = s.Name,
			TargetAmount = s.TargetAmount,
			SavedAmount = 0,
			IsShared = s.IsShared,
			OwnerId = currentUser.Id,
			Owner = currentUser
		};
		var userSavingGoal = new UserSavingGoal
		{
			ApplicationUserId = currentUser.Id,
			ApplicationUser = currentUser,
			SavingGoal = savingGoal
		};
		await _context.SavingGoals.AddAsync(savingGoal);
		await _context.UserSavingGoals.AddAsync(userSavingGoal);
		await _context.SaveChangesAsync();		
		var savingGoalDto = new SavingGoalDto
		{
			Id = savingGoal.Id,
			Name = savingGoal.Name,
			TargetAmount = savingGoal.TargetAmount,
			SavedAmount = savingGoal.SavedAmount,
			IsShared = savingGoal.IsShared,
			IsOwner = true			
		};
		return CreatedAtAction(
			nameof(GetSavingGoalById),
			new { id = savingGoalDto.Id },
			savingGoalDto
		);		
	}

	// PUT /api/savinggoals/{id}
	[HttpPut("{id}")]
	public async Task <IActionResult> UpdateSavingGoal(int id, UpdateSavingGoalDto s)
	{
		var currentUser = await _userManager.GetUserAsync(User);
		if (currentUser is null)
			return Unauthorized();	
		var savingGoal = await _context.SavingGoals
			.FirstOrDefaultAsync(g => g.OwnerId == currentUser.Id && g.Id == id);
		if (savingGoal is null)
			return NotFound();
		savingGoal.Name = s.Name;
		savingGoal.TargetAmount = s.TargetAmount;
		await _context.SaveChangesAsync();
		return NoContent();
	}


	// DELETE /api/savinggoals/{id}
	[HttpDelete("{id}")]
	public async Task <IActionResult> DeleteSavingGoal(int id)
	{
		var currentUser = await _userManager.GetUserAsync(User);
		if (currentUser is null)
			return Unauthorized();	
		var savingGoal = await _context.SavingGoals
			.FirstOrDefaultAsync(g => g.OwnerId == currentUser.Id && g.Id == id);
		if (savingGoal is null)
			return NotFound();
		 _context.SavingGoals.Remove(savingGoal);
		await _context.SaveChangesAsync();
		return NoContent();
	}


	// Members endpoints
	// GET /api/savinggoals/{id}/members
	// [HttpGet("{id}/members")]


	// POST /api/savinggoals/{id}/members
	// [HttpPost("{id}/members)"]

	// DELETE /api/savinggoals/{id}/members/{userId}
	// [HttpDelete("{id}/members/{userId}")]


	// Contribution endpoints
	// GET /api/savinggoals/{id}/contributions
	// [HttpGet("{id}/contributions")]

	// POST /api/savinggoals/{id}/contributions
	// [HttpPost("{id}/contributions")]

	// DELETE /api/savinggoals/{id}/contributions/{contributionId}
	// [HttpDelete("{id}/contributions/{contributionId}")]
 
}
