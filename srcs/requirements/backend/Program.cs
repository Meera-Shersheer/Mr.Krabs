using Microsoft.EntityFrameworkCore;

// builder is the object used to configure and prepare the application.
// var tells C# to infer the variable's type from the expression on the right
// WebApplicationBuilder builder = WebApplication.CreateBuilder(args);
var builder = WebApplication.CreateBuilder(args);

// Services is a collection where you register things your application will need.
// Registering a service tells ASP.NET Core how to provide that component when your application needs it.
// Add services to the container.


// Database
// You're giving AddDbContext a function that it can use to configure the database options.
// Think of it as saying:
// When configuring AppDbContext, take the options and configure them to use SQL Server.
builder.Services.AddDbContext<AppDbContext>(options =>
    options.UseSqlServer(
        builder.Configuration.GetConnectionString("DefaultConnection")));

// app (an object) is the built application that you configure and eventually run
var app = builder.Build();






app.Run();

