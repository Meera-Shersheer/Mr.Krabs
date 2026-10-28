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

    // [HttpGet]
 
}
