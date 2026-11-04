using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using backend.Dtos;
using backend.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.IdentityModel.Tokens;
using System.Security.Cryptography;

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

// TODO: identify the role and how it works
	[HttpPost("register")]
	public async Task<IActionResult> CreateUser([FromBody] CreateUserDto request)
	{
		// TODO: validate the email
		var newUser = new ApplicationUser
		{
			UserName = request.Email, // TODO: for now change later
			Email = request.Email
		};
		// The passwords have to have at least 6 characters,
		//  one character has to be in lowercase,
		// one has to be in uppercase,
		// and there has to be one non-digit character.
		var result = await _userManager.CreateAsync(newUser, request.Password);
		if (result.Succeeded)
		{
			// in the dto we communicate with json so the return statment should be formated as json
			return Ok(new { message = "Created successfully" });
			// this statement was causing the issue
			// Unexpected token 'C', "Created su"... is not valid JSON
			// return Ok("Created successfully!");
		}

		return BadRequest(result.Errors);
	}

	[HttpPost("login")]
	public async Task<IActionResult> Login([FromBody] LoginDto request)
	{
		var user = await _userManager.FindByEmailAsync(request.Email);
		if (user != null)
		{
			if (await _userManager.IsLockedOutAsync(user))
				return Unauthorized(new { message = "Account is temporarily locked. Try again later." });
			var passwordResult = await _userManager.CheckPasswordAsync(user, request.Password);
			if (passwordResult)
			{
				await _userManager.ResetAccessFailedCountAsync(user);
				var token = GenerateJwtToken(user);
				// new {Token = token, Message = "Logged in successfully!"}
				var response = new AuthResponseDto
				{
					Token = token,
					Username = user.UserName!,
					Email = user.Email!,
					Id = user.Id
				};
				return Ok(response);
			}
			else
				await _userManager.AccessFailedAsync(user);
		}
		return Unauthorized(new {message = "Invalid Credentials"});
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
			expires: DateTime.UtcNow.AddMinutes(30),
			signingCredentials: creds
		);

		return new JwtSecurityTokenHandler().WriteToken(token);
	}

	// Generates a Cryptographically Secure Pseudorandom Number (CSPRNG).
	// Standard GUIDs are predictable and insecure for authentication tokens.
	// This generates 64 bytes (512 bits) of high-entropy randomness and converts it to a database-safe Base64 string.
	private static string GenerateRefreshToken()
	{
		var randomNumber = new byte[64];
		using var rng = RandomNumberGenerator.Create();
		rng.GetBytes(randomNumber);
		return Convert.ToBase64String(randomNumber);
	}
}


