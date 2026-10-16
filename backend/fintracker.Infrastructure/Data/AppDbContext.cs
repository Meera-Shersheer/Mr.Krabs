using fintracker.Core.Entities;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace fintracker.Infrastructure.Data;

public class AppDbContext : IdentityDbContext <ApplicationUser>
{
	public AppDbContext(DbContextOptions <AppDbContext> options) : base(options)
	{

	}
}
