using System.Text;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Authorization;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using System.Text.Json.Serialization;
using backend.Data;
using backend.Models;
using backend.Hubs;
using backend.Services;
using System.Security.Claims;

// builder is the object used to configure and prepare the application.
// var tells C# to infer the variable's type from the expression on the right
// WebApplicationBuilder builder = WebApplication.CreateBuilder(args);
var builder = WebApplication.CreateBuilder(args);

var jwtKey = builder.Configuration["Jwt:Key"];
if (string.IsNullOrWhiteSpace(jwtKey))
{
    throw new InvalidOperationException(
        "Missing required configuration 'Jwt:Key'. Set it using .NET user-secrets or the Jwt__Key environment variable.");
}

var jwtKeyBytes = Encoding.UTF8.GetBytes(jwtKey);
if (jwtKeyBytes.Length < 32)
{
    throw new InvalidOperationException(
        "Configuration 'Jwt:Key' must be at least 32 UTF-8 bytes for HS256.");
}

var jwtIssuer = builder.Configuration["Jwt:Issuer"];
if (string.IsNullOrWhiteSpace(jwtIssuer))
{
    throw new InvalidOperationException(
        "Missing required configuration 'Jwt:Issuer'. Set it using .NET user-secrets or the Jwt__Issuer environment variable.");
}

var jwtAudience = builder.Configuration["Jwt:Audience"];
if (string.IsNullOrWhiteSpace(jwtAudience))
{
    throw new InvalidOperationException(
        "Missing required configuration 'Jwt:Audience'. Set it using .NET user-secrets or the Jwt__Audience environment variable.");
}

// Services is a collection where you register things your application will need.
// Registering a service tells ASP.NET Core how to provide that component when your application needs it.
// Add services to the container.


// Database
// AddDbContext is an extension method provided by EF Core
// You're giving AddDbContext a function that it can use to configure the database options.
// Think of it as saying:
// When configuring AppDbContext, take the options and configure them to use SQL Server.

// By default, AddDbContext registers AppDbContext with a scoped lifetime.
// That means:
// - At application startup: ASP.NET Core registers how to create the context.
// It doesn't create one permanent context for the entire application.
// - When an HTTP request needs it: ASP.NET Core creates a context instance.
// - During the same request: Other components requesting that context from
// the same DI scope generally receive the same instance.
// - For another HTTP request: A new scope normally means a new context instance.


// Each method registers services that ASP.NET Core can provide to your application through Dependency Injection.

builder.Services.AddCors(options =>
{
    options.AddPolicy("Frontend", policy =>
    {
        policy.WithOrigins("http://localhost:5173",
                "http://localhost:8000")
            .AllowAnyHeader()
            .AllowAnyMethod()
            .AllowCredentials();
    });
});

builder.Services.AddDbContext<AppDbContext>(options =>
    options.UseSqlServer(
        builder.Configuration.GetConnectionString("DefaultConnection")));

builder.Services.AddSingleton<ConnectionTracker>();

builder.Services.AddIdentity<ApplicationUser, IdentityRole>(options =>
{
	options.Password.RequiredLength = 8;
	options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(15); // Lock out for 15 mins
	options.Lockout.MaxFailedAccessAttempts = 5; // Lock out after 5 failed logins
	options.Lockout.AllowedForNewUsers = true; // Ensure this applies to everyone
})
.AddEntityFrameworkStores<AppDbContext>()
.AddDefaultTokenProviders();

builder.Services.AddScoped<HashedRecoveryCodeUserStore>();
builder.Services.AddScoped<IUserStore<ApplicationUser>>(services =>
    services.GetRequiredService<HashedRecoveryCodeUserStore>());

builder.Services.AddOptions<TokenLifetimeOptions>()
    .BindConfiguration("Jwt")
    .Validate(options => options.RefreshTokenValidityInDays > 0 &&
        options.RefreshTokenValidityInDays < (DateTime.MaxValue - DateTime.UtcNow).TotalDays,
        "Jwt:RefreshTokenValidityInDays must be a positive number of whole days within the supported date range.")
    .Validate(options => options.AccessTokenValidityInMinutes > 0,
        "Jwt:AccessTokenValidityInMinutes must be a positive number of whole minutes.")
    .Validate(options => options.TwoFactorEnrollmentTokenValidityInMinutes > 0,
        "Jwt:TwoFactorEnrollmentTokenValidityInMinutes must be a positive number of whole minutes.")
    .ValidateOnStart();

builder.Services.AddScoped<IEmailSender, SmtpEmailSender>();
builder.Services.AddScoped<AccountEmailService>();

builder.Services.AddAuthorization(options =>
{
    options.AddPolicy(ActiveAdminRequirement.PolicyName, policy =>
        policy.RequireAuthenticatedUser().AddRequirements(new ActiveAdminRequirement()));
});
builder.Services.AddScoped<IAuthorizationHandler, ActiveAdminAuthorizationHandler>();

builder.Services.AddScoped<ExportService>();
builder.Services.AddScoped<backend.Privacy.PersonalDataExportService>();
builder.Services.AddScoped<AccountDeletionService>();
builder.Services.AddSingleton<WorkspaceOwnershipSettings>();
builder.Services.AddScoped<AutomaticWorkspaceOwnership>();
builder.Services.AddSignalR();

builder.Services.AddControllers()
    .AddJsonOptions(options =>
    {
        options.JsonSerializerOptions.Converters.Add(
            new JsonStringEnumConverter()
        );
    }); // to send enums as strings instead of int in JSON for the frontend to understand

builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(options =>
{
    options.AddSecurityDefinition(JwtBearerDefaults.AuthenticationScheme, new OpenApiSecurityScheme
    {
        Type = SecuritySchemeType.Http,
        Scheme = "bearer",
        BearerFormat = "JWT"
    });
    options.OperationFilter<BearerSwaggerOperationFilter>();
});

var authentication = builder.Services.AddAuthentication(options =>
{
    options.DefaultAuthenticateScheme = JwtBearerDefaults.AuthenticationScheme;
    options.DefaultChallengeScheme = JwtBearerDefaults.AuthenticationScheme;
})
.AddJwtBearer(options =>
{
    options.TokenValidationParameters = new TokenValidationParameters
    {
        ValidateIssuer = true,
        ValidateAudience = true,
        ValidateLifetime = true,
        ValidateIssuerSigningKey = true,
        ValidIssuer = builder.Configuration["Jwt:Issuer"],
        ValidAudience = builder.Configuration["Jwt:Audience"],
        IssuerSigningKey = new SymmetricSecurityKey( Encoding.UTF8.GetBytes(builder.Configuration["Jwt:Key"]!))
    };


    options.Events = new JwtBearerEvents
    {
        OnTokenValidated = async context =>
        {
            var db = context.HttpContext.RequestServices.GetRequiredService<AppDbContext>();
            if (!await AccountSessions.IsCurrentAsync(context.Principal, db, context.HttpContext.RequestAborted))
                context.Fail("The session is no longer active.");
        },

        OnMessageReceived = context =>
		{
			var accessToken = context.Request.Query["access_token"];
			var path = context.HttpContext.Request.Path;

			if (!string.IsNullOrEmpty(accessToken) &&
				path.StartsWithSegments("/hubs/financial-tracker"))
			{
				context.Token = accessToken;
			}

			return Task.CompletedTask;
		}
    };
});

var google = GoogleSignInOptions.Read(builder.Configuration);
builder.Services.AddSingleton(google);
google.Configure(authentication);

// app (an object) is the built application that you configure and eventually run
var app = builder.Build();

await using (var scope = app.Services.CreateAsyncScope())
{
	var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
	await dbContext.Database.MigrateAsync();
}

// the methods below starts with "Use" add middleware to the HTTP request pipeline

// Applies your configured CORS policy to requests.
using (var scope = app.Services.CreateScope())
{
    // Validate before contacting the database for role seeding.
    _ = scope.ServiceProvider.GetRequiredService<Microsoft.Extensions.Options.IOptions<TokenLifetimeOptions>>().Value;
    var roleManager = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole>>();
    string[] roles = ["Admin", "User"];

    foreach (var role in roles)
    {
        if (!await roleManager.RoleExistsAsync(role))
        {
            var result = await roleManager.CreateAsync(new IdentityRole(role));
            if (!result.Succeeded && !await roleManager.RoleExistsAsync(role))
            {
                var codes = string.Join(", ", result.Errors.Select(error => error.Code));
                throw new InvalidOperationException($"Could not seed the {role} role. Identity errors: {codes}");
            }
        }
    }

    var recoveryStore = scope.ServiceProvider.GetRequiredService<HashedRecoveryCodeUserStore>();
    await recoveryStore.HashExistingRecoveryCodesAsync();
}

// Use the declared content type when a browser handles API or HTML responses.
app.Use(async (context, next) =>
{
    context.Response.Headers["X-Content-Type-Options"] = "nosniff";
    await next(context);
});

app.UseCors("Frontend");

// Identifies the user based on authentication information, such as a JWT or cookie and builds the user's identity
app.UseAuthentication();

// Checks whether the identified user has permission to access a resource.
app.UseAuthorization();

app.UseSwagger();
app.UseSwaggerUI();
google.UsePublicOrigin(app);
app.UseAuthentication();
app.UseAuthorization();
app.MapControllers();

// exposes your Hub at a URL that clients can connect to
// https://localhost/hubs/financial-tracker
app.MapHub<FinancialTrackerHub>("/hubs/financial-tracker", options => options.CloseOnAuthenticationExpiration = true);

app.MapHub<FinancialTrackerHub>("/api/privacy/events", options =>
{
    options.Transports = Microsoft.AspNetCore.Http.Connections.HttpTransportType.LongPolling;
    options.CloseOnAuthenticationExpiration = true;
});
app.Run();
