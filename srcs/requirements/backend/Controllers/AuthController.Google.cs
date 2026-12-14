using System.Security.Claims;
using backend.Dtos;
using backend.Hubs;
using backend.Models;
using backend.Services;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Google;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace backend.Controllers;

public partial class AuthController
{
	[HttpGet("google")]
	[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
	public async Task<IActionResult> StartGoogleSignIn(
		[FromServices] GoogleSignInOptions google, [FromServices] SignInManager<ApplicationUser> signIn)
	{
		if (!google.Enabled)
		{
			return Problem(statusCode: 503, title: "Google sign-in is not configured.");
		}

		await HttpContext.SignOutAsync(IdentityConstants.ExternalScheme);
		var properties = signIn.ConfigureExternalAuthenticationProperties(
			    GoogleDefaults.AuthenticationScheme,
			    google.CompletionUrl(success: true));

			properties.Parameters["prompt"] = "select_account";

			return Challenge(properties, GoogleDefaults.AuthenticationScheme);
	}			
	private async Task<IActionResult> CompleteGoogleEnrollmentAsync(
    ApplicationUser user, UserLoginInfo? externalLogin)
	{
	    await using var transaction = await _db.Database.BeginTransactionAsync(HttpContext.RequestAborted);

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

	    await transaction.CommitAsync(HttpContext.RequestAborted);
	    await HttpContext.SignOutAsync(IdentityConstants.ExternalScheme);

	    return RequireTwoFactorSetup(user);
	}

	[HttpPost("google/complete")]
	[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
	[ProducesResponseType<AuthResponseDto>(StatusCodes.Status200OK)]
	[ProducesResponseType<TwoFactorRequiredResponse>(StatusCodes.Status202Accepted)]
	[ProducesResponseType<GoogleLinkRequiredResponse>(StatusCodes.Status409Conflict)]
	public async Task<IActionResult> CompleteGoogleSignIn(
		[FromBody] GoogleLoginDto request, [FromServices] SignInManager<ApplicationUser> signIn)
	{
		var login = await signIn.GetExternalLoginInfoAsync();
		if (login == null || login.LoginProvider != GoogleDefaults.AuthenticationScheme)
		{
			return Unauthorized(new { message = "Start Google sign-in again." });
		}

		var email = login.Principal.FindFirstValue(ClaimTypes.Email);
		var verified = login.Principal.FindFirstValue(GoogleSignInOptions.VerifiedEmailClaim);
		if (string.IsNullOrWhiteSpace(email) || !string.Equals(verified, "true", StringComparison.OrdinalIgnoreCase))
		{
			await HttpContext.SignOutAsync(IdentityConstants.ExternalScheme);
			return StatusCode(403, new { message = "Google must provide a verified email address." });
		}

		var user = await _userManager.FindByLoginAsync(login.LoginProvider, login.ProviderKey);
		UserLoginInfo? link = null;
		if (user == null)
		{
			user = await _userManager.FindByEmailAsync(email);
			if (user == null)
			{
				return await RegisterWithGoogleAsync(login, email);
			}

			// A matching email is not proof of ownership of an existing local account.
			if (string.IsNullOrEmpty(request.Password))
			{
				return Conflict(new GoogleLinkRequiredResponse(RequiresAccountLink: true));
			}

			if (await _userManager.IsLockedOutAsync(user))
			{
				return InvalidCredentials();
			}

			if (!await _userManager.CheckPasswordAsync(user, request.Password))
			{
				return await RecordFailedLoginAsync(user);
			}

			link = login;
		}

		if (await _userManager.IsLockedOutAsync(user))
		{
			return InvalidCredentials();
		}

		if (!user.EmailConfirmed)
		{
			return StatusCode(403, new { message = "Please confirm your email before logging in." });
		}

		IActionResult result;
		if (user.TwoFactorEnabled)
		{
			result = await CompleteTwoFactorLoginAsync(user, request, link);
		}
		else
		{
			result = await CompleteGoogleEnrollmentAsync(user, link);
		}
		if (result is OkObjectResult)
		{
			await HttpContext.SignOutAsync(IdentityConstants.ExternalScheme);
		}

		return result;
	}

	private async Task<IActionResult> RegisterWithGoogleAsync(ExternalLoginInfo login, string email)
	{
		// Google is authoritative for Gmail and verified Workspace domains.
		if (!email.EndsWith("@gmail.com", StringComparison.OrdinalIgnoreCase) &&
			string.IsNullOrWhiteSpace(login.Principal.FindFirstValue(GoogleSignInOptions.HostedDomainClaim)))
		{
			await HttpContext.SignOutAsync(IdentityConstants.ExternalScheme);
			return StatusCode(403, new
			{
				message = "Register and confirm this email on our site before linking your Google account."
			});
		}

		var user = new ApplicationUser { UserName = email, Email = email, EmailConfirmed = true };
		await using var transaction = await _db.Database.BeginTransactionAsync(HttpContext.RequestAborted);
		var created = await _userManager.CreateAsync(user);
		if (!created.Succeeded)
		{
			return IdentityValidationError("registration", created);
		}

		var role = await _userManager.AddToRoleAsync(user, "User");
		if (!role.Succeeded)
		{
			return IdentityFailure("assign default role", role);
		}
		var linked = await _userManager.AddLoginAsync(user, login);
		if (!linked.Succeeded)
		{
			return IdentityFailure("link external login", linked);
		}

		var personalWorkspace = new Workspace
		{
			Name = "My workspace",
			Type = WorkspaceType.Personal
		};
		_db.WorkspaceMembers.Add(new WorkspaceMember
		{
			UserId = user.Id,
			Workspace = personalWorkspace,
			Role = WorkspaceRole.Owner
		});
		await _db.SaveChangesAsync(HttpContext.RequestAborted);

		await transaction.CommitAsync(HttpContext.RequestAborted);
		await _hubContext.SendAdminDashboardChangedToAdminsAsync(_db, HttpContext.RequestAborted);
		await HttpContext.SignOutAsync(IdentityConstants.ExternalScheme);

		return RequireTwoFactorSetup(user);
	}
}
