using System.Security.Cryptography;
using System.Text.Json;
using backend.Dtos;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Mvc;

namespace fintracker.API.Controllers;

public partial class AuthController
{
    private const string RefreshCookieName = "__Secure-ft-refresh";
    private const string RefreshRequestHeader = "X-CSRF-Protection";

    private sealed record RefreshCredential(string UserId, string Token);
    private sealed record IssuedSession(AuthResponseDto Response, string RefreshToken, DateTimeOffset Expires);

    private RefreshCredential? ReadRefreshCookie()
    {
        if (!Request.Cookies.TryGetValue(RefreshCookieName, out var cookie) || cookie.Length > 4096)
        {
            return null;
        }

        try
        {
            return JsonSerializer.Deserialize<RefreshCredential>(_refreshCookieProtector.Unprotect(cookie));
        }
        catch (Exception exception) when (exception is CryptographicException or FormatException or JsonException)
        {
            return null;
        }
    }

    private OkObjectResult SessionResponse(IssuedSession session, object? body = null)
    {
        var credential = new RefreshCredential(session.Response.Id, session.RefreshToken);
        var cookie = _refreshCookieProtector.Protect(JsonSerializer.Serialize(credential));
        return new RefreshCookieResult(body ?? session.Response, cookie, session.Expires);
    }

    // The custom header requires a CORS preflight when called from another origin.
    private IActionResult MissingRefreshRequestHeader() =>
        StatusCode(StatusCodes.Status403Forbidden, new { message = $"Send {RefreshRequestHeader}: 1." });

    private static CookieOptions RefreshCookieOptions(DateTimeOffset? expires = null) => new()
    {
        HttpOnly = true,
        Secure = true,
        SameSite = SameSiteMode.Strict,
        Path = "/api", // Match both /api/Auth in Swagger and /api/auth in the frontend.
        Expires = expires
    };

    private sealed class RefreshCookieResult(object body, string cookie, DateTimeOffset expires)
        : OkObjectResult(body)
    {
        public override void OnFormatting(ActionContext context)
        {
            base.OnFormatting(context);
            // MVC writes the cookie only after the action and its transaction finish successfully.
            context.HttpContext.Response.Cookies.Append(RefreshCookieName, cookie, RefreshCookieOptions(expires));
        }
    }
}
