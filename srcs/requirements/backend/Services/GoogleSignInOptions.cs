using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Google;
using Microsoft.AspNetCore.Authentication.OAuth.Claims;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.WebUtilities;

namespace backend.Services;

public sealed class GoogleSignInOptions
{
    public const string Route = "/api/auth/google";
    public const string Callback = Route + "/callback";
    public const string VerifiedEmailClaim = "google_email_verified";
    public const string HostedDomainClaim = "google_hosted_domain";

    private string? ClientId { get; init; }
    private string? ClientSecret { get; init; }
    private string CompletionPath { get; init; } = "/swagger/index.html";
    private Uri? PublicOrigin { get; init; }
    private Uri? CompletionOrigin { get; init; }

    public bool Enabled => ClientId != null;

    public static GoogleSignInOptions Read(IConfiguration configuration)
    {
        var section = configuration.GetSection("Authentication:Google");
        var clientId = section["ClientId"]?.Trim();
        var clientSecret = section["ClientSecret"]?.Trim();
        if (string.IsNullOrEmpty(clientId) && string.IsNullOrEmpty(clientSecret))
        {
            return new GoogleSignInOptions();
        }

        if (string.IsNullOrEmpty(clientId) || string.IsNullOrEmpty(clientSecret))
        {
            throw new InvalidOperationException("Google sign-in needs both Authentication:Google:ClientId and ClientSecret.");
        }

        var completionPath = section["CompletionPath"] ?? "/swagger/index.html";
        if (!completionPath.StartsWith('/') || completionPath.StartsWith("//", StringComparison.Ordinal) ||
            completionPath.Any(char.IsWhiteSpace) || completionPath.IndexOfAny(['\\', '?', '#', '%']) >= 0)
        {
            throw new InvalidOperationException("Authentication:Google:CompletionPath must be a same-origin path.");
        }

        Uri? origin = null;
        var configuredOrigin = section["PublicOrigin"];
        if (!string.IsNullOrWhiteSpace(configuredOrigin) &&
            (!Uri.TryCreate(configuredOrigin, UriKind.Absolute, out origin) ||
                (origin.Scheme != Uri.UriSchemeHttps && !(origin.Scheme == Uri.UriSchemeHttp && origin.IsLoopback)) ||
                origin.AbsolutePath != "/" || origin.UserInfo.Length > 0 ||
                origin.Query.Length > 0 || origin.Fragment.Length > 0))
        {
            throw new InvalidOperationException("Authentication:Google:PublicOrigin must be an HTTPS origin or an HTTP loopback origin.");
        }

        var configuredCompletionOrigin = section["CompletionOrigin"];
        if (string.IsNullOrWhiteSpace(configuredCompletionOrigin) ||
            !Uri.TryCreate(configuredCompletionOrigin, UriKind.Absolute, out var completionOrigin) ||
            (completionOrigin.Scheme != Uri.UriSchemeHttps &&  !(completionOrigin.Scheme == Uri.UriSchemeHttp && completionOrigin.IsLoopback)) ||
            completionOrigin.AbsolutePath != "/" || completionOrigin.UserInfo.Length > 0 ||
            completionOrigin.Query.Length > 0 || completionOrigin.Fragment.Length > 0)
        {
            throw new InvalidOperationException( "Authentication:Google:CompletionOrigin must be an HTTPS origin or an HTTP loopback origin.");
        }

        return new GoogleSignInOptions
        {
            ClientId = clientId,
            ClientSecret = clientSecret,
            CompletionPath = completionPath,
            PublicOrigin = origin,
            CompletionOrigin = completionOrigin
        };
    }

    public string CompletionUrl(bool success)
    {
        var path = QueryHelpers.AddQueryString( CompletionPath, "oauth", success ? "google" : "error");
        
        return new Uri(CompletionOrigin!, path).ToString();
    }


    public void Configure(AuthenticationBuilder authentication)
    {
        if (!Enabled)
        {
            return;
        }

        authentication.AddGoogle(options =>
        {
            options.ClientId = ClientId!;
            options.ClientSecret = ClientSecret!;
            options.SignInScheme = IdentityConstants.ExternalScheme;
            options.CallbackPath = Callback;
            options.SaveTokens = false;
            options.UserInformationEndpoint = "https://openidconnect.googleapis.com/v1/userinfo";
            options.ClaimActions.MapJsonKey(VerifiedEmailClaim, "email_verified");
            options.ClaimActions.MapJsonKey(HostedDomainClaim, "hd");
            options.Events.OnRemoteFailure = context =>
            {
                context.HandleResponse();
                context.Response.Redirect(CompletionUrl(success: false));
                return Task.CompletedTask;
            };
        });
    }

    public void UsePublicOrigin(WebApplication app)
    {
        if (PublicOrigin == null)
        {
            return;
        }

        // Build the same Google redirect URI on challenge and callback, including behind TLS termination.
        var host = HostString.FromUriComponent(PublicOrigin);
        app.Use(async (context, next) =>
        {
            if (context.Request.Path.StartsWithSegments(Route))
            {
                context.Request.Scheme = PublicOrigin.Scheme;
                context.Request.Host = host;
            }

            await next(context);
        });
    }
}
