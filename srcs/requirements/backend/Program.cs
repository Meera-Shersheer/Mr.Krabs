using System.Text;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Identity;
using Microsoft.IdentityModel.Tokens;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using System.Text.Json.Serialization;
using backend.Data;
using backend.Models;
using backend.Privacy;
using backend.Services;
using backend.Hubs;


// builder is the object used to configure and prepare the application.
// var tells C# to infer the variable's type from the expression on the right
// WebApplicationBuilder builder = WebApplication.CreateBuilder(args);
var namespaceMaintenance = args is ["--audit-backup-namespaces"] or ["--backfill-backup-namespaces"];
var builder = WebApplication.CreateBuilder(namespaceMaintenance ? Array.Empty<string>() : args);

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
        policy.WithOrigins("http://localhost:5173")
              .AllowAnyHeader()
              .AllowAnyMethod();
    });
});

builder.Services.AddDbContext<AppDbContext>(options =>
    options.UseSqlServer(
        builder.Configuration.GetConnectionString("DefaultConnection")));

builder.Services.AddIdentity<ApplicationUser, IdentityRole>(options =>
{
	options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(15); // Lock out for 15 mins
	options.Lockout.MaxFailedAccessAttempts = 5; // Lock out after 5 failed logins
	options.Lockout.AllowedForNewUsers = true; // Ensure this applies to everyone
}).AddEntityFrameworkStores<AppDbContext>();

builder.Services.AddAuthentication(options =>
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
		IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(builder.Configuration["Jwt:Key"]!))
	};
});

builder.Services.AddAuthorization();
builder.Services.AddSwaggerGen();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddControllers()
    .AddJsonOptions(options =>
    {
        options.JsonSerializerOptions.Converters.Add(
            new JsonStringEnumConverter()
        );
    }); // to send enums as strings instead of int in JSON for the frontend to understand

builder.Services.AddScoped<ExportService>();
builder.Services.AddScoped<PrivacyEmail>();
builder.Services.AddScoped<AccountDeletionService>();
builder.Services.AddScoped<PersonalDataExportService>();
builder.Services.AddScoped<IEmailSender, SmtpEmailSender>();
builder.Services.AddHostedService<ExportDecisionEmailWorker>();
builder.Services.AddScoped<ImportService>();
builder.Services.AddSignalR();

// app (an object) is the built application that you configure and eventually run
var app = builder.Build();

if (namespaceMaintenance)
{
    await using var scope = app.Services.CreateAsyncScope();
    var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    try
    {
        Environment.ExitCode = await BackupNamespaceBackfill.RunAsync(
            context, app.Configuration, apply: args[0] == "--backfill-backup-namespaces");
    }
    catch (Exception)
    {
        Console.Error.WriteLine("The namespace maintenance operation failed.");
        Environment.ExitCode = 1;
    }
    return;
}

// the methods below starts with "Use" add middleware to the HTTP request pipeline

// Applies your configured CORS policy to requests.
app.UseCors("Frontend");

// Identifies the user based on authentication information, such as a JWT or cookie and builds the user's identity
app.UseAuthentication();

// Checks whether the identified user has permission to access a resource.
app.UseAuthorization();

app.UseSwagger();
app.UseSwaggerUI();

// Maps your controller actions to HTTP endpoints
app.MapControllers();

// exposes your Hub at a URL that clients can connect to
// https://localhost/hubs/financial-tracker
app.MapHub<FinancialTrackerHub>("/hubs/financial-tracker");
// Browser privacy clients use bearer-authenticated long polling through the existing /api proxy.
app.MapHub<FinancialTrackerHub>("/api/privacy/events", options =>
{
    options.Transports = Microsoft.AspNetCore.Http.Connections.HttpTransportType.LongPolling;
    options.CloseOnAuthenticationExpiration = true;
});

app.Run();

