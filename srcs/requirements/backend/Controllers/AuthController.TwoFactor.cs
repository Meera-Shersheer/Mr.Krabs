using System.Text.Json;
using backend.Dtos;
using backend.Models;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using Microsoft.IdentityModel.Tokens;

namespace fintracker.API.Controllers;

public partial class AuthController
{
	private const string TwoFactorTokenProvider = "FinancialTracker";
	private const string UsedAuthenticatorCodesToken = "UsedAuthenticatorCodes";
	private const string InvalidAuthenticatorCode = "InvalidAuthenticatorCode";
	private const string EnrollmentTokenAudience = "two-factor-enrollment";

	[Authorize(AuthenticationSchemes = JwtBearerDefaults.AuthenticationScheme)]
	[AllowAnonymous]
	[HttpPost("2fa/setup")]
	[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
	[ProducesResponseType<TwoFactorSetupResponse>(StatusCodes.Status200OK)]
	public async Task<IActionResult> SetupTwoFactor([FromBody] TwoFactorSetupDto request)
	{
	    var (user, failure) = await ValidateEnrollmentTokenAsync();
	    if (failure != null)
	    {
	        return failure;
	    }

	    var key = await _userManager.GetAuthenticatorKeyAsync(user!);

	    if (string.IsNullOrEmpty(key))
	    {
	        var result = await _userManager.ResetAuthenticatorKeyAsync(user!);
	        if (!result.Succeeded)
	        {
	            return IdentityFailure("set up authenticator", result);
	        }

	        key = await _userManager.GetAuthenticatorKeyAsync(user!);
	    }

	    return string.IsNullOrEmpty(key)
	        ? Problem(statusCode: 500, title: "The authenticator key could not be created.")
	        : Ok(new TwoFactorSetupResponse(key));
	}


	private async Task<(ApplicationUser? User, IActionResult? Failure)>
	    ValidateEnrollmentTokenAsync()
	{
	    var authorization = Request.Headers.Authorization.ToString();

	    if (!authorization.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase))
	    {
	        return (null, Unauthorized(new { message = "Enrollment authorization is required." }));
	    }

	    var jwtSettings = _config.GetSection("Jwt");
	    var handler = new JwtSecurityTokenHandler { MapInboundClaims = false };

	    var validation = new TokenValidationParameters
	    {
	        ValidIssuer = jwtSettings["Issuer"],
	        ValidAudience = EnrollmentTokenAudience,
	        ValidateIssuer = true,
	        ValidateAudience = true,
	        ValidateIssuerSigningKey = true,
	        IssuerSigningKey = new SymmetricSecurityKey(
	            Encoding.UTF8.GetBytes(jwtSettings["Key"]!)),
	        ValidateLifetime = true,
	        ValidAlgorithms = [SecurityAlgorithms.HmacSha256]
	    };

	    ClaimsPrincipal principal;

	    try
	    {
	        principal = handler.ValidateToken(
	            authorization["Bearer ".Length..].Trim(),
	            validation,
	            out _);
	    }
	    catch (Exception exception) when (
	        exception is SecurityTokenException or ArgumentException)
	    {
	        return (null, Unauthorized(new { message = "Invalid or expired enrollment token." }));
	    }

	    if (principal.FindFirst("purpose")?.Value != "two-factor-enrollment")
	    {
	        return (null, Unauthorized(new { message = "Invalid enrollment token." }));
	    }

	    var userId = principal.FindFirst(JwtRegisteredClaimNames.Sub)?.Value;
	    if (string.IsNullOrWhiteSpace(userId))
	    {
	        return (null, Unauthorized(new { message = "Invalid enrollment token." }));
	    }

	    var user = await _userManager.FindByIdAsync(userId);

	    if (user == null ||
	        !user.EmailConfirmed ||
	        await _userManager.IsLockedOutAsync(user) ||
	        user.TwoFactorEnabled)
	    {
	        return (null, Unauthorized(new { message = "Enrollment is no longer available. Please log in again." }));
	    }

	    return (user, null);
	}

	[AllowAnonymous]
	[HttpPost("2fa/enable")]
	[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
	[ProducesResponseType<TwoFactorEnableResponse>(StatusCodes.Status200OK)]
	public async Task<IActionResult> EnableTwoFactor([FromBody] TwoFactorEnableDto request)
	{
	    var (user, failure) = await ValidateEnrollmentTokenAsync();
	    if (failure != null)
	    {
	        return failure;
	    }

	    await using var transaction = await _db.Database.BeginTransactionAsync(HttpContext.RequestAborted);

	    var proof = await VerifySecondFactorAsync(user!, request.TwoFactorCode, null);
	    if (!proof.Succeeded)
	    {
	        return await RejectSecondFactorAsync(user!, proof, transaction);
	    }

	    var codes = await _userManager.GenerateNewTwoFactorRecoveryCodesAsync(user!, 10);
	    if (codes == null)
	    {
	        _logger.LogError("Identity could not save two-factor recovery codes.");
	        return Problem(statusCode: 500, title: "Recovery codes could not be created.");
	    }

	    var resetCount = await _userManager.ResetAccessFailedCountAsync(user!);
	    if (!resetCount.Succeeded)
	    {
	        return IdentityFailure("reset sign-in failure count", resetCount);
	    }

	    ClearRefreshCredential(user!);

	    var enabled = await _userManager.SetTwoFactorEnabledAsync(user!, true);
	    if (!enabled.Succeeded)
	    {
	        return IdentityFailure("enable two-factor authentication", enabled);
	    }

	    var (session, sessionResult) = await IssueSessionAsync(user!);
	    if (!sessionResult.Succeeded)
	    {
	        return IdentityFailure("save login session", sessionResult);
	    }

	    await transaction.CommitAsync(HttpContext.RequestAborted);
	    return Ok(new TwoFactorEnableResponse(codes.ToArray(), session));
	}

	[Authorize(AuthenticationSchemes = JwtBearerDefaults.AuthenticationScheme)]
	[ProducesResponseType(StatusCodes.Status204NoContent)]

	private async Task<IActionResult> CompleteTwoFactorLoginAsync(
		ApplicationUser user, TwoFactorProofDto request, UserLoginInfo? externalLogin = null)
	{
		if (request.TwoFactorCode == null && request.RecoveryCode == null)
		{
			return Accepted(new TwoFactorRequiredResponse(RequiresTwoFactor: true));
		}

		// Consume the code and persist the session together. A failed save leaves the code usable.
		await using var transaction = await _db.Database.BeginTransactionAsync(HttpContext.RequestAborted);
		var proof = await VerifySecondFactorAsync(user, request.TwoFactorCode, request.RecoveryCode);
		if (!proof.Succeeded)
		{
			return await RejectSecondFactorAsync(user, proof, transaction);
		}

		var result = await CompleteLoginAsync(user, externalLogin);
		if (result is OkObjectResult)
		{
			await transaction.CommitAsync(HttpContext.RequestAborted);
		}

		return result;
	}

	private async Task<(ApplicationUser? User, IActionResult? Failure)> VerifyTwoFactorSettingsPasswordAsync(string password)
	{
		var user = await _userManager.GetUserAsync(User);
		if (user == null || !user.EmailConfirmed || await _userManager.IsLockedOutAsync(user))
		{
			return (null, InvalidCredentials());
		}

		if (!await _userManager.CheckPasswordAsync(user, password))
		{
			return (null, await RecordFailedLoginAsync(user));
		}

		return (user, null);
	}

	private async Task<IdentityResult> VerifySecondFactorAsync(ApplicationUser user, string? code, string? recoveryCode)
	{
		if (recoveryCode != null)
		{
			return await _userManager.RedeemTwoFactorRecoveryCodeAsync(user, recoveryCode.Trim());
		}

		if (code == null ||
			!await _userManager.VerifyTwoFactorTokenAsync(user, _userManager.Options.Tokens.AuthenticatorTokenProvider, code))
		{
			return IdentityResult.Failed(new IdentityError { Code = InvalidAuthenticatorCode });
		}

		// Identity verifies the time window. Its token store tracks accepted codes across API requests.
		var stored = await _userManager.GetAuthenticationTokenAsync(user, TwoFactorTokenProvider, UsedAuthenticatorCodesToken);
		var usedCodes = stored == null ? new Dictionary<string, long>() : JsonSerializer.Deserialize<Dictionary<string, long>>(stored)!;
		var now = DateTimeOffset.UtcNow;
		var cutoff = now.ToUnixTimeSeconds();
		usedCodes = usedCodes.Where(entry => entry.Value > cutoff).ToDictionary();
		var codeHash = Convert.ToHexString(HashRefreshToken(code));
		// Keep accepted codes longer than Identity's five 30-second validation steps.
		if (!usedCodes.TryAdd(codeHash, now.AddMinutes(3).ToUnixTimeSeconds()))
		{
			return IdentityResult.Failed(new IdentityError { Code = InvalidAuthenticatorCode });
		}

		return await _userManager.SetAuthenticationTokenAsync(
			user, TwoFactorTokenProvider, UsedAuthenticatorCodesToken, JsonSerializer.Serialize(usedCodes));
	}

	private async Task<IActionResult> RejectSecondFactorAsync(
		ApplicationUser user, IdentityResult proof, IDbContextTransaction transaction)
	{
		if (IsConcurrencyFailure(proof))
		{
			return InvalidCredentials();
		}

		if (!proof.Errors.Any(error => error.Code is InvalidAuthenticatorCode or nameof(IdentityErrorDescriber.RecoveryCodeRedemptionFailed)))
		{
			return IdentityFailure("verify two-factor credential", proof);
		}

		var reply = await RecordFailedLoginAsync(user);
		await transaction.CommitAsync(HttpContext.RequestAborted);
		return reply;
	}
}
