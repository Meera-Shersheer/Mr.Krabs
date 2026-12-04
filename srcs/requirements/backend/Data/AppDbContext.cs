// using backend.Models;
// using Microsoft.EntityFrameworkCore;

// // A database context (DbContext) in Entity Framework Core is the class that acts as
// // the bridge between your C# application and your database.
// // Think of it as the object your backend uses to communicate with SQL Server and work
// // with your database tables through C# objects.


using backend.Models;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;

namespace backend.Data;

public class AppDbContext : IdentityDbContext<ApplicationUser>
{
    // This constructor receives configuration for your context and passes it to the parent DbContext constructor.
    // That configuration can tell EF Core which database provider to use (SQL Server, for example)
    // and how to connect to the database.
    public AppDbContext(DbContextOptions<AppDbContext> options)
        : base(options)
    {
    }

    // Represents entities in the database you can query and modify through EF Core
    public DbSet<Transaction> Transactions { get; set; }
    public DbSet<Category> Categories { get; set; }
    // public DbSet<Budget> Budgets { get; set; }
    // public DbSet<SavingGoal> SavingGoals { get; set; }
    // public DbSet<UserSavingGoal> UserSavingGoals { get; set; }
    // public DbSet<Notification> Notifications { get; set; }

    // Model: EF Core's representation of your application's database structure.
    // You generally don't call this method yourself.
    // You override it so EF Core can call your version at the appropriate time.
    // Think of this method as a configuration tool that EF Core gives you while it is constructing its model.
    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        // The keyword base means refer to the parent-class implementation.
        // The child has added behavior while preserving the parent's behavior.
        base.OnModelCreating(modelBuilder);


        // Configure the Amount column.
        modelBuilder.Entity<Transaction>()
            .Property(t => t.Amount)
            .HasPrecision(18, 2);
    }

}

// Method provided by DbSet:
// ToListAsync()	        Retrieve all matching records
// FirstOrDefaultAsync()	Get the first match, or null
// SingleOrDefaultAsync()	Get zero or one match; throws if multiple matches exist
// AnyAsync()	            Check whether a matching record exists
// CountAsync()	            Count matching records
// Where()              	Filter records
// OrderBy()	            Sort records
// Skip() / Take()	        Support pagination
// Add() / AddAsync()	    Add a new entity to the set
// Remove()	                Mark an entity for deletion
