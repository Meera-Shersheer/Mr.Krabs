using backend.Dtos;
using backend.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;

namespace fintracker.API.Controllers;


[ApiController]
[Route("api/[controller]")]

public class AuthController : ControllerBase
{
	private readonly UserManager<ApplicationUser> _userManager;

	// The framework injects the UserManager here automatically
	public AuthController(UserManager<ApplicationUser> userManager)
	{
		_userManager = userManager;
	}


	[HttpPost("create")]
	public async Task<IActionResult> CreateUser([FromBody] CreateItemDto request)
	{
	    // Now you can use request.Name and request.SecretCode
		var newUser = new ApplicationUser
		{
			UserName = request.Email, // TODO: for now change later
			Email = request.Email
		};
		var result = await _userManager.CreateAsync(newUser, request.Password);
		if (result.Succeeded)
		{
			return Ok("Created successfully!");
		}

		return BadRequest(result.Errors);
	}

	[HttpPost("login")]
	public async Task<IActionResult> Login([FromBody] LoginDto request)
	{
		var user = await _userManager.FindByEmailAsync(request.Email);
		if (user != null)
		{
			var passwordResult = await _userManager.CheckPasswordAsync(user, request.Password);
			if (passwordResult)
				return Ok("Logged in successfully!");
			else
				return Unauthorized("Invalid Password");
		}
		return Unauthorized("Invalid Email");
	}
}


