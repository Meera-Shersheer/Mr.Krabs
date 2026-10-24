using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using backend.Dtos;
using backend.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.IdentityModel.Tokens;

namespace fintracker.API.Controllers;


[ApiController]
[Route("api/[controller]")]

public class AuthController : ControllerBase
{
	private readonly UserManager<ApplicationUser> _userManager;
	private readonly IConfiguration _config;

	public AuthController(UserManager<ApplicationUser> userManager, IConfiguration config)
	{
		_userManager = userManager;
		_config = config;
	}


	[HttpPost("create")]
	public async Task<IActionResult> CreateUser([FromBody] CreateItemDto request)
	{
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
			{
				var token = GenerateJwtToken(user);
				return Ok(new {Token = token, Message = "Logged in successfully!"});
			}
		}
		return Unauthorized("Invalid Cridentials");
	}

	private string GenerateJwtToken(ApplicationUser user)
	{
		var jwtSettings = _config.GetSection("Jwt");
		var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtSettings["Key"]!));

		var claims = new List<Claim>
		{
			new Claim(JwtRegisteredClaimNames.Sub, user.Id),
			new Claim(JwtRegisteredClaimNames.Email, user.Email!),
			new Claim(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString())
		};

		var creds = new SigningCredentials(key, SecurityAlgorithms.HmacSha256);

		var token = new JwtSecurityToken(
			issuer: jwtSettings["Issuer"],
			audience: jwtSettings["Audience"],
			claims: claims,
			expires: DateTime.UtcNow.AddHours(2),
			signingCredentials: creds
		);

		return new JwtSecurityTokenHandler().WriteToken(token);
	}
}


