using fintracker.API.Entities;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace fintracker.API.Data;

public class AppDbContext : IdentityDbContext <ApplicationUser>
{
	public AppDbContext(DbContextOptions <AppDbContext> options) : base(options)
	{

	}
}
