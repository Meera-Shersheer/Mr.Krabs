// using backend.Models;
// using Microsoft.EntityFrameworkCore;

// // A database context (DbContext) in Entity Framework Core is the class that acts as
// // the bridge between your C# application and your database.
// // Think of it as the object your backend uses to communicate with SQL Server and work
// // with your database tables through C# objects.

// public class AppDbContext : DbContext
// {
//     // This constructor receives configuration for your context and passes it to the parent DbContext constructor.
//     // That configuration can tell EF Core which database provider to use (SQL Server, for example)
//     // and how to connect to the database.
//     public AppDbContext(DbContextOptions<AppDbContext> options)
//         : base(options)
//     {
//     }

//     // Represents entities in the database you can query and modify through EF Core
//     public DbSet<User> Users { get; set; }
//     public DbSet<Transaction> Transactions { get; set; }
//     public DbSet<Category> Categories { get; set; }
//     public DbSet<Budget> Budgets { get; set; }
//     public DbSet<SavingGoal> SavingGoals { get; set; }
//     public DbSet<UserSavingGoal> UserSavingGoals { get; set; }
//     public DbSet<Notification> Notifications { get; set; }

// }

using backend.Models;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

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

    // public DbSet<Transaction> Transactions { get; set; }
    // public DbSet<Category> Categories { get; set; }
    // public DbSet<Budget> Budgets { get; set; }
    // public DbSet<SavingGoal> SavingGoals { get; set; }
    // public DbSet<UserSavingGoal> UserSavingGoals { get; set; }
    // public DbSet<Notification> Notifications { get; set; }
}

