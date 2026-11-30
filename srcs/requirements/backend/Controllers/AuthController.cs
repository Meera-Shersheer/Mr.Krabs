using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using backend.Dtos;
using backend.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.IdentityModel.Tokens;
using backend.Data;

namespace backend.Controllers;


[ApiController]
[Route("api/[controller]")]

public class AuthController : ControllerBase
{
	private readonly UserManager<ApplicationUser> _userManager;
	private readonly IConfiguration _config;
	private readonly AppDbContext _context;

	public AuthController(UserManager<ApplicationUser> userManager, IConfiguration config, AppDbContext context)
	{
		_userManager = userManager;
		_config = config;
		_context = context;
	}

// TODO: identify the role and how it works
	[HttpPost("register")]
	public async Task<IActionResult> CreateUser([FromBody] CreateUserDto request)
	{
		// TODO: validate the email
		var newUser = new ApplicationUser
		{
			FullName = request.FullName.Trim(),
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
			var personalWorkspace = new Workspace
			{
				Name = "My workspace",
				Type = WorkspaceType.Personal
			};

			var workspaceMember = new WorkspaceMember
			{
				UserId = newUser.Id,
				Workspace = personalWorkspace,
				Role = WorkspaceRole.Owner
			};

			_context.Workspaces.Add(personalWorkspace);
			_context.WorkspaceMembers.Add(workspaceMember);
			// keep for now but change later to a database transaction so all the three models are saved together or fail together
			await _context.SaveChangesAsync();			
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
}

