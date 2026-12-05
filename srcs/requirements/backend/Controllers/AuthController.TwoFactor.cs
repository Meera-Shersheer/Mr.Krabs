using System.Text.Json;
using backend.Dtos;
using backend.Models;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace fintracker.API.Controllers;

public partial class AuthController
{
	private const string TwoFactorTokenProvider = "FinancialTracker";
	private const string UsedAuthenticatorCodesToken = "UsedAuthenticatorCodes";
	private const string InvalidAuthenticatorCode = "InvalidAuthenticatorCode";

	[Authorize(AuthenticationSchemes = JwtBearerDefaults.AuthenticationScheme)]
	[HttpPost("2fa/setup")]
	[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
	[ProducesResponseType<TwoFactorSetupResponse>(StatusCodes.Status200OK)]
	public async Task<IActionResult> SetupTwoFactor([FromBody] TwoFactorSetupDto request)
	{
		var (user, failure) = await VerifyTwoFactorSettingsPasswordAsync(request.Password);
		if (failure != null)
		{
			return failure;
		}

		if (user!.TwoFactorEnabled)
		{
			return Conflict(new { message = "Two-factor authentication is already enabled." });
		}

		var key = await _userManager.GetAuthenticatorKeyAsync(user);
		if (string.IsNullOrEmpty(key))
		{
			var result = await _userManager.ResetAuthenticatorKeyAsync(user);
			if (!result.Succeeded)
			{
				return IdentityFailure("set up authenticator", result);
			}

			key = await _userManager.GetAuthenticatorKeyAsync(user);
		}

		return string.IsNullOrEmpty(key)
			? Problem(statusCode: 500, title: "The authenticator key could not be created.")
			: Ok(new TwoFactorSetupResponse(key));
	}

	[Authorize(AuthenticationSchemes = JwtBearerDefaults.AuthenticationScheme)]
	[HttpPost("2fa/enable")]
	[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
	[ProducesResponseType<TwoFactorEnableResponse>(StatusCodes.Status200OK)]
	public async Task<IActionResult> EnableTwoFactor([FromBody] TwoFactorEnableDto request)
	{
		var (user, failure) = await VerifyTwoFactorSettingsPasswordAsync(request.Password);
		if (failure != null)
		{
			return failure;
		}

		if (user!.TwoFactorEnabled)
		{
			return Conflict(new { message = "Two-factor authentication is already enabled." });
		}

		await using var transaction = await _db.Database.BeginTransactionAsync(HttpContext.RequestAborted);
		var proof = await VerifySecondFactorAsync(user, request.TwoFactorCode, null);
		if (!proof.Succeeded)
		{
			return await RejectSecondFactorAsync(user, proof, transaction);
		}

		var codes = await _userManager.GenerateNewTwoFactorRecoveryCodesAsync(user, 10);
		if (codes == null)
		{
			_logger.LogError("Identity could not save two-factor recovery codes.");
			return Problem(statusCode: 500, title: "Recovery codes could not be created.");
		}

		// Sessions issued before enrollment must sign in again before they can refresh.
		ClearRefreshCredential(user);
		var result = await _userManager.SetTwoFactorEnabledAsync(user, true);
		if (!result.Succeeded)
		{
			return IdentityFailure("enable two-factor authentication", result);
		}

		await transaction.CommitAsync(HttpContext.RequestAborted);
		return Ok(new TwoFactorEnableResponse(codes.ToArray()));
	}

	[Authorize(AuthenticationSchemes = JwtBearerDefaults.AuthenticationScheme)]
	[HttpPost("2fa/disable")]
	[ProducesResponseType(StatusCodes.Status204NoContent)]
	public async Task<IActionResult> DisableTwoFactor([FromBody] TwoFactorDisableDto request)
	{
		if (request.TwoFactorCode == null && request.RecoveryCode == null)
		{
			return BadRequest(new { message = "An authenticator code or a recovery code is required." });
		}

		var (user, failure) = await VerifyTwoFactorSettingsPasswordAsync(request.Password);
		if (failure != null)
		{
			return failure;
		}

		if (!user!.TwoFactorEnabled)
		{
			return Conflict(new { message = "Two-factor authentication is already disabled." });
		}

		await using var transaction = await _db.Database.BeginTransactionAsync(HttpContext.RequestAborted);
		var proof = await VerifySecondFactorAsync(user, request.TwoFactorCode, request.RecoveryCode);
		if (!proof.Succeeded)
		{
			return await RejectSecondFactorAsync(user, proof, transaction);
		}

		var reset = await _userManager.ResetAuthenticatorKeyAsync(user);
		if (!reset.Succeeded)
		{
			return IdentityFailure("reset authenticator key", reset);
		}

		var clearUsedCodes = await _userManager.RemoveAuthenticationTokenAsync(
			user, TwoFactorTokenProvider, UsedAuthenticatorCodesToken);
		if (!clearUsedCodes.Succeeded)
		{
			return IdentityFailure("clear used authenticator codes", clearUsedCodes);
		}

		// The next enrollment generates a fresh set of recovery codes.
		ClearRefreshCredential(user);
		var result = await _userManager.SetTwoFactorEnabledAsync(user, false);
		if (!result.Succeeded)
		{
			return IdentityFailure("disable two-factor authentication", result);
		}

		await transaction.CommitAsync(HttpContext.RequestAborted);
		return NoContent();
	}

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
