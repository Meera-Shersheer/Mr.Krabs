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
    // [HttpGet]

	// GET /api/savinggoals/{id}
	// [HttpGet("{id}")]

	// POST /api/savinggoals
	// [HttpPost]

	// PUT /api/savinggoals/{id}
	// [HttpPut("{id}")]

	// DELETE /api/savinggoals/{id}
	// [HttpDelete("{id}")]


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
