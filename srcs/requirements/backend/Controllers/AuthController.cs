using System.IdentityModel.Tokens.Jwt;
using System.Net.Mail;
using System.Security.Claims;
using System.Text;
using backend.Data;
using backend.Dtos;
using backend.Models;
using backend.Services;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;

using System.Security.Cryptography;
using System.Text.Encodings.Web;

namespace backend.Controllers;


[ApiController]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
[Route("api/[controller]")]

public partial class AuthController : ControllerBase
{
	private readonly UserManager<ApplicationUser> _userManager;
	private readonly AppDbContext _db;
	private readonly IDataProtector _refreshCookieProtector;
	private readonly TokenLifetimeOptions _tokenLifetimes;
	private readonly IConfiguration _config;
	private readonly IWebHostEnvironment _environment;
	private readonly IEmailSender _emailSender;
	private readonly ILogger<AuthController> _logger;

	public AuthController(
		UserManager<ApplicationUser> userManager,
		AppDbContext db,
		IDataProtectionProvider dataProtection,
		IOptions<TokenLifetimeOptions> tokenLifetimeOptions,
		IConfiguration config,
		IWebHostEnvironment environment,
		IEmailSender emailSender,
		ILogger<AuthController> logger)
	{
		_userManager = userManager;
		_db = db;
		_refreshCookieProtector = dataProtection.CreateProtector("FinancialTracker.RefreshCookie.v1");
		_tokenLifetimes = tokenLifetimeOptions.Value;
		_config = config;
		_environment = environment;
		_emailSender = emailSender;
		_logger = logger;
	}

	// Public signup assigns the default User role. Admin access is granted separately.
	[HttpPost("register")]
	public async Task<IActionResult> CreateUser([FromBody] CreateUserDto request)
	{
		// CreateUserDto validates the email format before the action runs.
		var newUser = new ApplicationUser
		{
			FullName = request.FullName.Trim(),
			UserName = request.Email, // TODO: Decide whether usernames should be separate from email.
			Email = request.Email
		};
		// Identity requires at least eight characters, with lowercase, uppercase, a digit, and a symbol.
		// Save the user and default role together so a failed role assignment rolls back signup.
		await using (var transaction = await _db.Database.BeginTransactionAsync(HttpContext.RequestAborted))
		{

			// in the dto we communicate with json so the return statment should be formated as json
			// this statement was causing the issue
			// Unexpected token 'C', "Created su"... is not valid JSON
			// return Ok("Created successfully!");
			var result = await _userManager.CreateAsync(newUser, request.Password);
			if (!result.Succeeded)
			{
				return IdentityValidationError("registration", result);
			}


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

			_db.Workspaces.Add(personalWorkspace);
			_db.WorkspaceMembers.Add(workspaceMember);
			// keep for now but change later to a database transaction so all the three models are saved together or fail together
			await _db.SaveChangesAsync(HttpContext.RequestAborted);


			var roleResult = await _userManager.AddToRoleAsync(newUser, "User");
			if (!roleResult.Succeeded)
			{
				return IdentityFailure("assign default role", roleResult);
			}

			await transaction.CommitAsync(HttpContext.RequestAborted);
		}

		// Send email after the commit so a delivery failure can be retried through resend-confirmation.
		if (!await SendConfirmationEmailAsync(newUser))
		{
			return StatusCode(503, new
			{
				message = "The account was created, but the confirmation email could not be sent. Request another confirmation email and try again."
			});
		}

		return Ok(new { message = "Account created. Check your email to confirm your account." });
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
	public async Task<IActionResult> ResetPassword([FromBody] ResetPasswordDto request) =>
		await ResetUserPasswordAsync(await _userManager.FindByEmailAsync(request.Email), request.Token, request.NewPassword);

	private async Task<IActionResult> ResetUserPasswordAsync(ApplicationUser? user, string encodedToken, string newPassword)
	{
		string token;
		try
		{
			token = Encoding.UTF8.GetString(WebEncoders.Base64UrlDecode(encodedToken));
		}
		catch (FormatException)
		{
			return BadRequest(new { message = "Invalid or expired password reset token." });
		}

		if (user == null)
		{
			return BadRequest(new { message = "Invalid or expired password reset token." });
		}

		// Identity saves revocation with the new password only after validating the reset.
		ClearRefreshCredential(user);

		var result = await _userManager.ResetPasswordAsync(user, token, newPassword);
		if (!result.Succeeded)
		{
			if (result.Errors.Any(error => error.Code == "InvalidToken"))
			{
				return BadRequest(new { message = "Invalid or expired password reset token." });
			}

			return result.Errors.All(error => error.Code.StartsWith("Password", StringComparison.Ordinal))
				? IdentityValidationError(nameof(ResetPasswordDto.NewPassword), result)
				: IdentityFailure("reset password", result);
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
			return result.Errors.Any(error => error.Code == nameof(IdentityErrorDescriber.InvalidToken))
				? BadRequest(new { message = "Invalid or expired confirmation token." })
				: IdentityFailure("confirm email", result);
		}

		return Ok(new { message = "Email confirmed successfully. You can now log in." });
	}

	[HttpPost("login")]
	[ProducesResponseType<AuthResponseDto>(StatusCodes.Status200OK)]
	[ProducesResponseType<TwoFactorRequiredResponse>(StatusCodes.Status202Accepted)]
	public async Task<IActionResult> Login([FromBody] LoginDto request)
	{
		var user = await _userManager.FindByEmailAsync(request.Email);
		// Use the same public response for unknown accounts, lockout, and bad passwords.
		if (user == null || await _userManager.IsLockedOutAsync(user))
		{
			return InvalidCredentials();
		}

		if (!await _userManager.CheckPasswordAsync(user, request.Password))
		{
			return await RecordFailedLoginAsync(user);
		}

		if (!user.EmailConfirmed)
		{
			return StatusCode(403, new { message = "Please confirm your email before logging in." });
		}

		// A correct password alone must not reset failures or issue tokens for a 2FA account.
		if (user.TwoFactorEnabled)
		{
			return await CompleteTwoFactorLoginAsync(user, request);
		}

		return RequireTwoFactorSetup(user);
	}

	private async Task<IActionResult> RecordFailedLoginAsync(ApplicationUser user)
	{
		var failedAttempt = await _userManager.AccessFailedAsync(user);
		return failedAttempt.Succeeded || IsConcurrencyFailure(failedAttempt)
			? InvalidCredentials()
			: IdentityFailure("record failed sign-in", failedAttempt);
	}

	private async Task<IActionResult> CompleteLoginAsync(ApplicationUser user, UserLoginInfo? externalLogin = null)
	{
		if (externalLogin != null)
		{
			var link = await _userManager.AddLoginAsync(user, externalLogin);
			if (!link.Succeeded)
			{
				return IdentityFailure("link external login", link);
			}
		}

		var resetCount = await _userManager.ResetAccessFailedCountAsync(user);
		if (!resetCount.Succeeded)
		{
			return IdentityFailure("reset sign-in failure count", resetCount);
		}

		if (!user.TwoFactorEnabled)
		{
			throw new InvalidOperationException("Cannot issue a session before two-factor authentication is enabled.");
		}

		var (session, result) = await IssueSessionAsync(user);
		return result.Succeeded ? SessionResponse(session) : IdentityFailure("save login session", result);
	}

	[HttpPost("refresh")]
	[ProducesResponseType<AuthResponseDto>(StatusCodes.Status200OK)]
	public async Task<IActionResult> Refresh([FromHeader(Name = RefreshRequestHeader)] string? csrfProtection)
	{
		if (csrfProtection != "1")
		{
			return MissingRefreshRequestHeader();
		}

		var credential = ReadRefreshCookie();
		if (credential == null)
		{
			return InvalidSession();
		}

		var user = await _userManager.FindByIdAsync(credential.UserId);
		var tokenHash = HashRefreshToken(credential.Token);
		if (user == null)
		{
			return InvalidSession();
		}

		// A concurrent write can change Identity's stamp without replacing the session.
		// Reload once and check the credential and account state again before retrying.
		for (var attempt = 0; ; attempt++)
		{
			// The database decides whether this refresh credential is still current and unexpired.
			if (!MatchesRefreshCredential(user, tokenHash) ||
				user.RefreshTokenExpiryTime <= DateTime.UtcNow ||
				!user.EmailConfirmed || !user.TwoFactorEnabled ||
				await _userManager.IsLockedOutAsync(user))
			{
				return InvalidSession();
			}

			// Rotation is complete only after Identity saves the replacement credential.
			var (session, result) = await IssueSessionAsync(user);
			if (result.Succeeded)
			{
				return SessionResponse(session);
			}

			if (!IsConcurrencyFailure(result))
			{
				return IdentityFailure("rotate refresh token", result);
			}

			if (!await ReloadUserAsync(user) || !MatchesRefreshCredential(user, tokenHash))
			{
				return InvalidSession();
			}

			if (attempt == 1)
			{
				return IdentityFailure("rotate refresh token", result);
			}
		}
	}

	[HttpPost("logout")]
	[ProducesResponseType(StatusCodes.Status204NoContent)]
	public async Task<IActionResult> Logout([FromHeader(Name = RefreshRequestHeader)] string? csrfProtection)
	{
		if (csrfProtection != "1")
		{
			return MissingRefreshRequestHeader();
		}

		var credential = ReadRefreshCookie();
		if (credential == null)
		{
			Response.Cookies.Delete(RefreshCookieName, RefreshCookieOptions());
			return NoContent();
		}

		var user = await _userManager.FindByIdAsync(credential.UserId);
		var tokenHash = HashRefreshToken(credential.Token);
		// Repeated logout is harmless, and an older credential cannot revoke a newer session.
		if (user == null || !MatchesRefreshCredential(user, tokenHash))
		{
			return NoContent();
		}

		for (var attempt = 0; ; attempt++)
		{
			ClearRefreshCredential(user);
			var result = await _userManager.UpdateAsync(user);
			if (result.Succeeded)
			{
				Response.Cookies.Delete(RefreshCookieName, RefreshCookieOptions());
				return NoContent();
			}

			if (!IsConcurrencyFailure(result))
			{
				return IdentityFailure("revoke refresh token", result);
			}

			if (!await ReloadUserAsync(user) || !MatchesRefreshCredential(user, tokenHash))
			{
				return NoContent();
			}

			if (attempt == 1)
			{
				return IdentityFailure("revoke refresh token", result);
			}
		}
	}

	private async Task<bool> SendConfirmationEmailAsync(ApplicationUser user)
	{
		try
		{
			var token = await _userManager.GenerateEmailConfirmationTokenAsync(user);
			var encodedToken = WebEncoders.Base64UrlEncode(Encoding.UTF8.GetBytes(token));
			var link = HtmlEncoder.Default.Encode(BuildEmailLink(ConfirmationPath, user.Id, encodedToken));
			var htmlMessage = $$"""
				<p>Confirm your email address to finish setting up your Financial Tracker account.</p>
				<p><a href="{{link}}">Confirm email address</a></p>
				<p>If you did not request an account, you can ignore this email.</p>
				""";

			await _emailSender.SendEmailAsync(
				user.Email!,
				"Confirm your Financial Tracker account",
				htmlMessage);
			return true;
		}
		catch (Exception exception) when (
			exception is SmtpException or InvalidOperationException or FormatException or ArgumentException)
		{
			_logger.LogError(exception, "Failed to send an email confirmation message.");
			return false;
		}
	}

	private async Task SendPasswordResetEmailAsync(ApplicationUser user)
	{
		try
		{
			var token = await _userManager.GeneratePasswordResetTokenAsync(user);
			var encodedToken = WebEncoders.Base64UrlEncode(Encoding.UTF8.GetBytes(token));
			var link = HtmlEncoder.Default.Encode(BuildEmailLink(PasswordResetPath, user.Id, encodedToken));
			var htmlMessage = $$"""
				<p>Use this link to choose a new password for your Financial Tracker account.</p>
				<p><a href="{{link}}">Reset password</a></p>
				<p>If you did not request a password reset, you can ignore this email.</p>
				""";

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

	private async Task<(IssuedSession Session, IdentityResult Result)> IssueSessionAsync(ApplicationUser user)
	{
		// Use the same Identity roles for the JWT claims and the response.
		var roles = await _userManager.GetRolesAsync(user);
		// Generate 64 cryptographically secure random bytes and encode them for the response.
		var refreshToken = Convert.ToBase64String(RandomNumberGenerator.GetBytes(64));
		var response = new AuthResponseDto
		{
			Token = GenerateJwtToken(user, roles),
			Username = user.UserName!,
			Email = user.Email!,
			Id = user.Id,
			Roles = roles
		};

		// SQL Server stores the hash. The refresh credential goes in the protected cookie.
		var expiry = DateTimeOffset.UtcNow.AddDays(_tokenLifetimes.RefreshTokenValidityInDays);
		user.RefreshToken = Convert.ToHexString(HashRefreshToken(refreshToken));
		user.RefreshTokenExpiryTime = expiry.UtcDateTime;
		var session = new IssuedSession(response, refreshToken, expiry);
		return (session, await _userManager.UpdateAsync(user));
	}

	private string GenerateJwtToken(ApplicationUser user, IList<string> roles)
	{
		var jwtSettings = _config.GetSection("Jwt");
		var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtSettings["Key"]!));
		var claims = new List<Claim>
		{
			new(JwtRegisteredClaimNames.Sub, user.Id),
			new(JwtRegisteredClaimNames.Email, user.Email!),
			new(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString()),
			new("two_factor", "true")
		};

		foreach (var role in roles)
		{
			claims.Add(new Claim(ClaimTypes.Role, role));
		}

		var token = new JwtSecurityToken(
			issuer: jwtSettings["Issuer"],
			audience: jwtSettings["Audience"],
			claims: claims,
			expires: DateTime.UtcNow.AddMinutes(_tokenLifetimes.AccessTokenValidityInMinutes),
			signingCredentials: new SigningCredentials(key, SecurityAlgorithms.HmacSha256));

		return new JwtSecurityTokenHandler().WriteToken(token);
	}

	private static byte[] HashRefreshToken(string token) => SHA256.HashData(Encoding.UTF8.GetBytes(token));

	private static bool MatchesRefreshCredential(ApplicationUser user, byte[] tokenHash)
	{
		Span<byte> storedHash = stackalloc byte[32];
		return user.RefreshToken is { Length: 64 } hash &&
			Convert.FromHexString(hash, storedHash, out _, out var bytesWritten) == System.Buffers.OperationStatus.Done &&
			bytesWritten == storedHash.Length &&
			CryptographicOperations.FixedTimeEquals(storedHash, tokenHash);
	}

	private static void ClearRefreshCredential(ApplicationUser user)
	{
		user.RefreshToken = null;
		user.RefreshTokenExpiryTime = DateTime.UtcNow;
	}

	private static bool IsConcurrencyFailure(IdentityResult result) =>
		result.Errors.Any(error => error.Code == nameof(IdentityErrorDescriber.ConcurrencyFailure));

	private async Task<bool> ReloadUserAsync(ApplicationUser user)
	{
		var entry = _db.Entry(user);
		await entry.ReloadAsync(HttpContext.RequestAborted);
		return entry.State != EntityState.Detached;
	}

	private IActionResult InvalidCredentials() =>
		Unauthorized(new { message = "Invalid credentials." });

	private IActionResult InvalidSession() =>
		Unauthorized(new { message = "Invalid or expired session. Please log in again." });

	private IActionResult IdentityValidationError(string field, IdentityResult result) =>
		ValidationProblem(new ValidationProblemDetails(new Dictionary<string, string[]>
		{
			[field] = result.Errors.Select(error => error.Description).ToArray()
		}));

	private IActionResult IdentityFailure(string operation, IdentityResult result)
	{
		_logger.LogError("Identity failed to {Operation}. Error codes: {ErrorCodes}",
			operation, string.Join(", ", result.Errors.Select(error => error.Code)));
		return Problem(statusCode: 500, title: "The authentication operation could not be completed.");
	}


	private string GenerateEnrollmentToken(ApplicationUser user)
	{
	    var jwtSettings = _config.GetSection("Jwt");
	    var key = new SymmetricSecurityKey(
	        Encoding.UTF8.GetBytes(jwtSettings["Key"]!));

	    var claims = new List<Claim>
	    {
	        new(JwtRegisteredClaimNames.Sub, user.Id),
	        new("purpose", "two-factor-enrollment")
	    };

	    var token = new JwtSecurityToken(
	        issuer: jwtSettings["Issuer"],
	        audience: "two-factor-enrollment",
	        claims: claims,
	        expires: DateTime.UtcNow.AddMinutes(_tokenLifetimes.TwoFactorEnrollmentTokenValidityInMinutes),
	        signingCredentials: new SigningCredentials(
	            key, SecurityAlgorithms.HmacSha256));

	    return new JwtSecurityTokenHandler().WriteToken(token);
	}

	private IActionResult RequireTwoFactorSetup(ApplicationUser user)
	{
	    return Accepted(new TwoFactorSetupRequiredResponse(
	        RequiresTwoFactorSetup: true,
	        EnrollmentToken: GenerateEnrollmentToken(user),
	        Email: user.Email!));
	}

}
