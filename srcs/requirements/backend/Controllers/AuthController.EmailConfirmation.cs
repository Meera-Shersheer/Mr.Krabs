using System.Text.Encodings.Web;
using backend.Dtos;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.WebUtilities;

namespace fintracker.API.Controllers;

public partial class AuthController
{
    private const string ConfirmationPath = "/api/auth/confirm-email";

    [HttpGet("confirm-email")]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public IActionResult OpenConfirmationLink([FromQuery] ConfirmEmailDto request)
    {
        // Email scanners can open GET links. Confirmation happens only when the user submits the form.
        var form = $$"""
            <form method="post" action="{{ConfirmationPath}}/browser">
                <input type="hidden" name="UserId" value="{{HtmlEncoder.Default.Encode(request.UserId)}}">
                <input type="hidden" name="Token" value="{{HtmlEncoder.Default.Encode(request.Token)}}">
                <button type="submit">Confirm email address</button>
            </form>
            """;

        return ConfirmationPage("Confirm your email", "Confirm this email address for your Financial Tracker account.", body: form);
    }

    [HttpPost("confirm-email/browser")]
    [Consumes("application/x-www-form-urlencoded")]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<IActionResult> ConfirmEmailFromBrowser([FromForm] ConfirmEmailDto request)
    {
        var result = await ConfirmEmail(request);
        return result switch
        {
            OkObjectResult => ConfirmationPage("Email confirmed", "You can now sign in to Financial Tracker."),
            BadRequestObjectResult => ConfirmationPage("Confirmation link unavailable",
                "This link is invalid or expired. Request a new confirmation email.", StatusCodes.Status400BadRequest),
            _ => ConfirmationPage("Confirmation unavailable", "Try again later.", StatusCodes.Status500InternalServerError)
        };
    }

    private string BuildEmailConfirmationLink(string userId, string token)
    {
        var configuredOrigin = _config["Email:PublicOrigin"] ?? _config["Authentication:Google:PublicOrigin"];
        if (string.IsNullOrWhiteSpace(configuredOrigin) && _environment.IsDevelopment())
        {
            configuredOrigin = "http://localhost:5231";
        }

        if (!Uri.TryCreate(configuredOrigin, UriKind.Absolute, out var origin) ||
            (origin.Scheme != Uri.UriSchemeHttps && !(origin.Scheme == Uri.UriSchemeHttp && origin.IsLoopback)) ||
            origin.AbsolutePath != "/" || origin.UserInfo.Length > 0 ||
            origin.Query.Length > 0 || origin.Fragment.Length > 0)
        {
            throw new InvalidOperationException("Email:PublicOrigin must be a public HTTPS origin or a local HTTP origin.");
        }

        var link = new Uri(origin, ConfirmationPath);
        return QueryHelpers.AddQueryString(link.AbsoluteUri, new Dictionary<string, string?>
        {
            ["userId"] = userId,
            ["token"] = token
        });
    }

    private ContentResult ConfirmationPage(string title, string message, int status = StatusCodes.Status200OK, string? body = null)
    {
        Response.Headers["Referrer-Policy"] = "no-referrer";
        Response.Headers["Content-Security-Policy"] = "default-src 'none'; form-action 'self'; frame-ancestors 'none'; base-uri 'none'";
        return new ContentResult
        {
            ContentType = "text/html; charset=utf-8",
            StatusCode = status,
            Content = $$"""
                <!doctype html>
                <html lang="en">
                <head>
                    <meta charset="utf-8">
                    <meta name="viewport" content="width=device-width, initial-scale=1">
                    <title>{{HtmlEncoder.Default.Encode(title)}}</title>
                </head>
                <body>
                    <main>
                        <h1>{{HtmlEncoder.Default.Encode(title)}}</h1>
                        <p>{{HtmlEncoder.Default.Encode(message)}}</p>
                        {{body}}
                    </main>
                </body>
                </html>
                """
        };
    }
}
