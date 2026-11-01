// using backend.Models;
// using Microsoft.EntityFrameworkCore;

// A database context (DbContext) in Entity Framework Core is the class that acts as
// the bridge between your C# application and your database.
// Think of it as the object your backend uses to communicate with SQL Server and work
// with your database tables through C# objects.


using backend.Models;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace backend.Data;

// here we're inherting from IdentityDbContext instead of DbContext because we want to use the default user tables provided by asp.net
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
    public DbSet<SavingGoal> SavingGoals { get; set; }
    public DbSet<UserSavingGoal> UserSavingGoals { get; set; }
    public DbSet<SavingGoalContribution> SavingGoalContributions { get; set; }
    // public DbSet<Budget> Budgets { get; set; }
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

        // Configure the TargetAmount column.
        modelBuilder.Entity<SavingGoal>()
            .Property(s => s.TargetAmount)
            .HasPrecision(18, 2);

        // Configure the SavedAmount column.
        modelBuilder.Entity<SavingGoal>()
            .Property(s => s.SavedAmount)
            .HasPrecision(18, 2);            

        // User -> Category: deleting a user deletes their categories
        modelBuilder.Entity<Category>()
            .HasOne(c => c.ApplicationUser)
            .WithMany(u => u.Categories)
            .HasForeignKey(c => c.ApplicationUserId)
            .OnDelete(DeleteBehavior.Cascade);

        // User -> Transaction: deleting a user deletes their transactions
        modelBuilder.Entity<Transaction>()
            .HasOne(t => t.ApplicationUser)
            .WithMany(u => u.Transactions)
            .HasForeignKey(t => t.ApplicationUserId)
            .OnDelete(DeleteBehavior.Cascade);

        // Category -> Transaction: prevent cascade through this relationship
        modelBuilder.Entity<Transaction>()
            .HasOne(t => t.Category) // each transaction has one category
            .WithMany(c => c.Transactions) // One category can be associated with many transactions
            .HasForeignKey(t => t.CategoryId) // CategoryId identifies the referenced category.
            .OnDelete(DeleteBehavior.NoAction);

        // User -> SavingGoal: deleting a user deletes their owned saving goals
        modelBuilder.Entity<SavingGoal>()
            .HasOne(s => s.Owner)
            .WithMany(u => u.SavingGoals)
            .HasForeignKey(s => s.OwnerId)
            .OnDelete(DeleteBehavior.Cascade);

        // User -> UserSavingGoal: prevent a second cascade path through the user
        modelBuilder.Entity<UserSavingGoal>()
            .HasOne(usg => usg.ApplicationUser)
            .WithMany(u => u.UserSavingGoals)
            .HasForeignKey(usg => usg.ApplicationUserId)
            .OnDelete(DeleteBehavior.NoAction);

        // SavingGoal -> UserSavingGoal: deleting a goal deletes its memberships
        modelBuilder.Entity<UserSavingGoal>()
            .HasOne(usg => usg.SavingGoal)
            .WithMany(s => s.UserSavingGoals)
            .HasForeignKey(usg => usg.SavingGoalId)
            .OnDelete(DeleteBehavior.Cascade);

        // User -> SavingGoalContribution: prevent a second cascade path through the user
        modelBuilder.Entity<SavingGoalContribution>()
            .HasOne(c => c.ApplicationUser)
            .WithMany(u => u.Contributions)
            .HasForeignKey(c => c.ApplicationUserId)
            .OnDelete(DeleteBehavior.NoAction);

        // SavingGoal -> SavingGoalContribution: deleting a goal deletes its contributions
        modelBuilder.Entity<SavingGoalContribution>()
            .HasOne(c => c.SavingGoal)
            .WithMany(s => s.Contributions)
            .HasForeignKey(c => c.SavingGoalId)
            .OnDelete(DeleteBehavior.Cascade);

        // Configure the Contribution Amount column.
        modelBuilder.Entity<SavingGoalContribution>()
            .Property(c => c.Amount)
            .HasPrecision(18, 2);

        // prevent the same user from joining the same saving goal more than once
        modelBuilder.Entity<UserSavingGoal>()
            .HasIndex(usg => new
            {
                usg.ApplicationUserId,
                usg.SavingGoalId
            })
            .IsUnique();  
             
        // This property is a concurrency token.
        // SQL Server generates its value.
        // EF Core should include its original value when updating the row.
        // If the row has changed since it was loaded, the update should fail.
        modelBuilder.Entity<SavingGoal>()
            .Property(s => s.RowVersion)
            .IsRowVersion();     
    }

}

// Delete a user: Their categories and transactions are deleted through the two direct cascade relationships.
// Delete a category: SQL Server blocks the deletion if transactions still reference it.
// Delete a transaction: Its category and user remain.
// Multiple cascade paths: The database won't cascade from a category to its transactions, eliminating the conflicting path.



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
// .Select()                transforms each item in a collection into something else. It doesn't primarily filter items; 
//                          it decides what each item should become.


// Where(): Which records do I want?
// FirstOrDefaultAsync(): Give me the first matching record.

// .OnDelete(DeleteBehavior.NoAction)
// Without an explicit setting, EF Core generally configures cascade deletion for required relationships.
//  Because CategoryId is a non-nullable int and Category is required, that relationship is required.
// With NoAction, SQL Server does not automatically delete the transactions when someone deletes a category.
//  If transactions still reference that category, the database prevents the category deletion.