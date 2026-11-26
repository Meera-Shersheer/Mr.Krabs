using System.IdentityModel.Tokens.Jwt;
using System.Net.Mail;
using System.Security.Claims;
using System.Text;
using backend.Dtos;
using backend.Models;
using backend.Services;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.IdentityModel.Tokens;
using System.Security.Cryptography;
using System.Text.Encodings.Web;

namespace fintracker.API.Controllers;


[ApiController]
[Route("api/[controller]")]

public class AuthController : ControllerBase
{
	private readonly UserManager<ApplicationUser> _userManager;
	private readonly IConfiguration _config;
	private readonly IEmailSender _emailSender;
	private readonly ILogger<AuthController> _logger;

	public AuthController(
		UserManager<ApplicationUser> userManager,
		IConfiguration config,
		IEmailSender emailSender,
		ILogger<AuthController> logger)
	{
		_userManager = userManager;
		_config = config;
		_emailSender = emailSender;
		_logger = logger;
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
			await _userManager.AddToRoleAsync(newUser, "User");
			if (!await SendConfirmationEmailAsync(newUser))
			{
				return StatusCode(503, new
				{
					message = "The account was created, but the confirmation email could not be sent. Request another confirmation email and try again."
				});
			}

			return Ok(new { message = "Account created. Check your email to confirm your account." });
		}

		return BadRequest(result.Errors);
	}

	[HttpPost("resend-confirmation")]
	public async Task<IActionResult> ResendConfirmation([FromBody] ResendConfirmationDto request)
	{
		var user = await _userManager.FindByEmailAsync(request.Email);
		if (user != null && !user.EmailConfirmed && !await SendConfirmationEmailAsync(user))
		{
			return StatusCode(503, new { message = "Email delivery is temporarily unavailable. Try again later." });
		}

		return Ok(new
		{
			message = "If an account exists and needs confirmation, a confirmation email has been sent."
		});
	}

	[HttpPost("forgot-password")]
	public async Task<IActionResult> ForgotPassword([FromBody] ForgotPasswordDto request)
	{
		var user = await _userManager.FindByEmailAsync(request.Email);
		if (user != null && user.EmailConfirmed && user.Email != null)
		{
			await SendPasswordResetEmailAsync(user);
		}

		return Ok(new
		{
			message = "If an account exists and is eligible for a password reset, a reset email has been sent."
		});
	}

	[HttpPost("reset-password")]
	public async Task<IActionResult> ResetPassword([FromBody] ResetPasswordDto request)
	{
		string token;
		try
		{
			token = Encoding.UTF8.GetString(WebEncoders.Base64UrlDecode(request.Token));
		}
		catch (FormatException)
		{
			return BadRequest(new { message = "Invalid or expired password reset token." });
		}

		var user = await _userManager.FindByEmailAsync(request.Email);
		if (user == null)
		{
			return BadRequest(new { message = "Invalid or expired password reset token." });
		}

		user.RefreshToken = null;
		user.RefreshTokenExpiryTime = DateTime.UtcNow;

		var result = await _userManager.ResetPasswordAsync(user, token, request.NewPassword);
		if (!result.Succeeded)
		{
			if (result.Errors.Any(error => error.Code == "InvalidToken"))
			{
				return BadRequest(new { message = "Invalid or expired password reset token." });
			}

			return BadRequest(new
			{
				message = "The new password does not meet the password requirements.",
				errors = result.Errors.Select(error => error.Description)
			});
		}

		return Ok(new { message = "Password reset successfully. Please log in with your new password." });
	}

	[HttpPost("confirm-email")]
	public async Task<IActionResult> ConfirmEmail([FromBody] ConfirmEmailDto request)
	{
		string token;
		try
		{
			token = Encoding.UTF8.GetString(WebEncoders.Base64UrlDecode(request.Token));
		}
		catch (FormatException)
		{
			return BadRequest(new { message = "Invalid or expired confirmation token." });
		}

		var user = await _userManager.FindByIdAsync(request.UserId);
		if (user == null)
		{
			return BadRequest(new { message = "Invalid or expired confirmation token." });
		}

		var result = await _userManager.ConfirmEmailAsync(user, token);
		if (!result.Succeeded)
		{
			return BadRequest(new { message = "Invalid or expired confirmation token." });
		}

		return Ok(new { message = "Email confirmed successfully. You can now log in." });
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
				if (!user.EmailConfirmed)
				{
					return StatusCode(403, new { message = "Please confirm your email before logging in." });
				}

				// Generate both tokens
				var token = await GenerateJwtToken(user);
				var refreshToken = GenerateRefreshToken();

				// _ is for disarding the variable and not show a variable
				// we save in the validity days
				// Set Expiration (e.g., 7 days) and attach to user entity
				// We use int.TryParse to safely fall back to 7 days if the appsettings key is missing
				_ = int.TryParse(_config["Jwt:RefreshTokenValidityInDays"] ?? "7", out int validityDays);
				user.RefreshToken = refreshToken;
				user.RefreshTokenExpiryTime = DateTime.UtcNow.AddDays(validityDays);

				// Persist the new refresh token to SQL Server
				var updateResult = await _userManager.UpdateAsync(user);
				if (!updateResult.Succeeded)
				{
					return StatusCode(500, new { message = "Database failure while saving refresh token." });
				}

				// Return the complete payload to React
				var response = new AuthResponseDto
				{
					Token = token,
					RefreshToken = refreshToken,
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

	private async Task<bool> SendConfirmationEmailAsync(ApplicationUser user)
	{
		var token = await _userManager.GenerateEmailConfirmationTokenAsync(user);
		var encodedToken = WebEncoders.Base64UrlEncode(Encoding.UTF8.GetBytes(token));
		var userId = HtmlEncoder.Default.Encode(user.Id);
		var safeToken = HtmlEncoder.Default.Encode(encodedToken);
		var htmlMessage = $$"""
			<p>To confirm your email, submit this JSON to <code>POST /api/auth/confirm-email</code>:</p>
			<pre>{"userId":"{{userId}}","token":"{{safeToken}}"}</pre>
			""";

		try
		{
			await _emailSender.SendEmailAsync(
				user.Email!,
				"Confirm your Financial Tracker account",
				htmlMessage);
			return true;
		}
		catch (Exception exception) when (
			exception is SmtpException or InvalidOperationException or FormatException)
		{
			_logger.LogError(exception, "Failed to send an email confirmation message.");
			return false;
		}
	}

	private async Task SendPasswordResetEmailAsync(ApplicationUser user)
	{
		var token = await _userManager.GeneratePasswordResetTokenAsync(user);
		var encodedToken = WebEncoders.Base64UrlEncode(Encoding.UTF8.GetBytes(token));
		var safeEmail = HtmlEncoder.Default.Encode(user.Email!);
		var safeToken = HtmlEncoder.Default.Encode(encodedToken);
		var htmlMessage = $$"""
			<p>To reset your password, submit this JSON to <code>POST /api/auth/reset-password</code>:</p>
			<pre>{"email":"{{safeEmail}}","token":"{{safeToken}}","newPassword":"YOUR_NEW_PASSWORD"}</pre>
			""";

		try
		{
			await _emailSender.SendEmailAsync(
				user.Email!,
				"Reset your Financial Tracker password",
				htmlMessage);
		}
		catch (Exception exception) when (
			exception is SmtpException or InvalidOperationException or FormatException or ArgumentException)
		{
			_logger.LogError(exception, "Failed to send a password reset message.");
		}
	}

	private async Task<string> GenerateJwtToken(ApplicationUser user)
	{
		var jwtSettings = _config.GetSection("Jwt");
		var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtSettings["Key"]!));


		var claims = new List<Claim>
		{
			new Claim(JwtRegisteredClaimNames.Sub, user.Id),
			new Claim(JwtRegisteredClaimNames.Email, user.Email!),
			new Claim(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString())
		};

		var userRoles = await _userManager.GetRolesAsync(user);
		foreach (var role in userRoles)
		{
			claims.Add(new Claim(ClaimTypes.Role, role));
		}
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

	private ClaimsPrincipal? GetPrincipalFromExpiredToken(string? token)
	{
		var jwtSettings = _config.GetSection("Jwt");
		var tokenValidationParameters = new TokenValidationParameters
		{
			ValidateAudience = true,
			ValidateIssuer = true,
			ValidAudience = jwtSettings["Audience"],
			ValidIssuer = jwtSettings["Issuer"],
			ValidateIssuerSigningKey = true,
			IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtSettings["Key"]!)),
			ValidateLifetime = false // Allow expired tokens to be read
		};

		var tokenHandler = new JwtSecurityTokenHandler();
		var principal = tokenHandler.ValidateToken(token, tokenValidationParameters, out SecurityToken securityToken);

		// Ensure the token is a valid JWT and uses the correct HMAC-SHA256 algorithm
		if (securityToken is not JwtSecurityToken jwtSecurityToken ||
			!jwtSecurityToken.Header.Alg.Equals(SecurityAlgorithms.HmacSha256, StringComparison.InvariantCultureIgnoreCase))
		{
			throw new SecurityTokenException("Invalid token format");
		}

		return principal;
	}

	[HttpPost("refresh")]
	public async Task<IActionResult> Refresh([FromBody] TokenRequestDto request)
	{
		// Decode the dead JWT to find the user
		var principal = GetPrincipalFromExpiredToken(request.AccessToken);
		if (principal == null)
			return BadRequest(new { message = "Invalid access token." });

		// .NET maps standard "email" to the long ClaimTypes URI during validation.
		// We check for ClaimTypes.Email first, falling back to JwtRegisteredClaimNames just in case mapping is disabled.
		var email = principal.Claims.FirstOrDefault(c => c.Type == ClaimTypes.Email)?.Value
				?? principal.Claims.FirstOrDefault(c => c.Type == JwtRegisteredClaimNames.Email)?.Value;

		// Prevent the ArgumentNullException by verifying the claim was actually found
		if (string.IsNullOrEmpty(email))
		{
			return BadRequest(new { message = "Invalid token structure: Email claim missing." });
		}

		var user = await _userManager.FindByEmailAsync(email);

		// Stateful Security Validation
		// Does the user exist?
		// Does the refresh token from React EXACTLY match the string in SQL Server?
		// Is the current UTC time strictly before the expiration time saved in SQL Server?
		if (user == null ||
			user.RefreshToken != request.RefreshToken ||
			user.RefreshTokenExpiryTime <= DateTime.UtcNow)
		{
			return BadRequest(new { message = "Invalid or expired refresh token. Please log in again." });
		}

		// Token Rotation
		// Generate a new JWT using GenerateJwtToken.
		// Generate a new Refresh Token using GenerateRefreshToken.
		// Calculate the new expiration date (UtcNow + validity days).
		// Update the user entity and save it via _userManager.UpdateAsync(user).

		var newJwtToken = await GenerateJwtToken(user);
		var newRefreshToken = GenerateRefreshToken();
		_ = int.TryParse(_config["Jwt:RefreshTokenValidityInDays"] ?? "7", out int validityDays);
		user.RefreshToken = newRefreshToken;
		user.RefreshTokenExpiryTime = DateTime.UtcNow.AddDays(validityDays);
		var updateResult = await _userManager.UpdateAsync(user);


		// Return the new pair to React
		var response = new AuthResponseDto
		{
			Token = newJwtToken,
			RefreshToken = newRefreshToken,
			Username = user.UserName!,
			Email = user.Email!,
			Id = user.Id
		};

		return Ok(response);
	}
}
