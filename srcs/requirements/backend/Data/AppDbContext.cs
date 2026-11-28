
// A database context (DbContext) in Entity Framework Core is the class that acts as
// the bridge between your C# application and your database.
// Think of it as the object your backend uses to communicate with SQL Server and work
// with your database tables through C# objects.



using backend.Models;
using backend.Privacy;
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
    public DbSet<Workspace> Workspaces { get; set; }
    public DbSet<WorkspaceMember> WorkspaceMembers { get; set; }
    public DbSet<WorkspaceInvitation> WorkspaceInvitations { get; set; }
    public DbSet<Transaction> Transactions { get; set; }
    public DbSet<Category> Categories { get; set; }
    public DbSet<SavingGoal> SavingGoals { get; set; }
    public DbSet<SavingGoalContribution> SavingGoalContributions { get; set; }
    public DbSet<Budget> Budgets { get; set; }
	public DbSet<ImportedRecordMapping> ImportedRecordMappings { get; set; }
    internal DbSet<BackupNamespaceState> BackupNamespaceStates => Set<BackupNamespaceState>();
    internal DbSet<ExportDecisionEmail> ExportDecisionEmails => Set<ExportDecisionEmail>();
    internal DbSet<ExportRequest> ExportRequests => Set<ExportRequest>();
    public DbSet<Notification> Notifications { get; set; }


    // Model: EF Core's representation of your application's database structure.
    // You generally don't call this method yourself.
    // You override it so EF Core can call your version at the appropriate time.
    // Think of this method as a configuration tool that EF Core gives you while it is constructing its model.
    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        // The keyword base means refer to the parent-class implementation.
        // The child has added behavior while preserving the parent's behavior.
        base.OnModelCreating(modelBuilder);

        modelBuilder.Entity<ExportRequest>(request =>
        {
            request.Property(row => row.Purpose).HasMaxLength(16);
            request.Property(row => row.Format).HasMaxLength(4);
            request.Property(row => row.Status).HasMaxLength(8);
            request.HasIndex(row => new { row.Status, row.SubmittedAt });
            request.HasIndex(row => new { row.UserId, row.SubmittedAt });
            request.HasIndex(row => new { row.UserId, row.Purpose, row.Format }).IsUnique()
                .HasFilter("[Status] = 'pending'");
            request.HasOne<ApplicationUser>().WithMany().HasForeignKey(row => row.UserId)
                .OnDelete(DeleteBehavior.Cascade);
        });


        modelBuilder.Entity<ExportDecisionEmail>(email =>
        {
            email.Property(row => row.Decision).HasMaxLength(8);
            email.HasIndex(row => row.NextAttemptAt);
            email.HasIndex(row => new { row.RequestId, row.Id });
            email.HasOne<ExportRequest>().WithMany().HasForeignKey(row => row.RequestId)
                .OnDelete(DeleteBehavior.Cascade);
        });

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

        modelBuilder.Entity<Workspace>()
            .Property(w => w.RowVersion)
            .IsRowVersion();

        // OnDelete() tells EF Core what should happen to related database records 
        // when the record on the principal (parent) side is deleted.
        // Workspace -> WorkspaceMember: deleting a workspace deletes its memberships
        modelBuilder.Entity<WorkspaceMember>()
            .HasOne(wm => wm.Workspace)
            .WithMany(w => w.Members)
            .HasForeignKey(wm => wm.WorkspaceId)
            .OnDelete(DeleteBehavior.Cascade);

        // User -> WorkspaceMember: if you delete a user, EF Core should not automatically 
        // delete the WorkspaceMember records associated with that user.
        modelBuilder.Entity<WorkspaceMember>()
            .HasOne(wm => wm.User)
            .WithMany(u => u.WorkspaceMemberships)
            .HasForeignKey(wm => wm.UserId)
            .OnDelete(DeleteBehavior.NoAction);

        // Prevent the same user from joining the same workspace more than once
        modelBuilder.Entity<WorkspaceMember>()
            .HasIndex(wm => new
            {
                wm.WorkspaceId,
                wm.UserId
            })
            .IsUnique();
            
        modelBuilder.Entity<WorkspaceMember>()
            .Property(i => i.RowVersion)
            .IsRowVersion();

        // Workspace -> WorkspaceInvitation: deleting a workspace deletes its invitations
        modelBuilder.Entity<WorkspaceInvitation>()
            .HasOne(i => i.Workspace)
            .WithMany(w => w.Invitations)
            .HasForeignKey(i => i.WorkspaceId)
            .OnDelete(DeleteBehavior.Cascade);

        // User -> WorkspaceInvitation: prevent deleting an inviter from cascading through invitations
        modelBuilder.Entity<WorkspaceInvitation>()
            .HasOne(i => i.Inviter)
            .WithMany(u => u.SentWorkspaceInvitations)
            .HasForeignKey(i => i.InviterUserId)
            .OnDelete(DeleteBehavior.NoAction);

        modelBuilder.Entity<WorkspaceInvitation>()
            .Property(i => i.RowVersion)
            .IsRowVersion();

        modelBuilder.Entity<WorkspaceInvitation>()
            .HasIndex(i => new
            {
                i.WorkspaceId,
                i.InviteeEmail
            })
            .IsUnique()
            .HasFilter("[Status] = 0");

        // Workspace -> Category: deleting a workspace deletes its categories
        modelBuilder.Entity<Category>()
            .HasOne(c => c.Workspace)
            .WithMany(w => w.Categories)
            .HasForeignKey(c => c.WorkspaceId)
            .OnDelete(DeleteBehavior.Cascade);

        // User -> Category: prevent deleting a user from cascading through their created categories
        modelBuilder.Entity<Category>()
            .HasOne(c => c.CreatedByUser)
            .WithMany(u => u.CreatedCategories)
            .HasForeignKey(c => c.CreatedByUserId)
            .OnDelete(DeleteBehavior.NoAction);

        // ensures unique category name per WorkspaceId
        modelBuilder.Entity<Category>()
            .HasIndex(c => new { c.WorkspaceId, c.Name })
            .IsUnique();

        modelBuilder.Entity<Category>()
            .Property(i => i.RowVersion)
            .IsRowVersion();            

        // Workspace -> Transaction: deleting a workspace deletes its transactions
        modelBuilder.Entity<Transaction>()
            .HasOne(t => t.Workspace)
            .WithMany(w => w.Transactions)
            .HasForeignKey(t => t.WorkspaceId)
            .OnDelete(DeleteBehavior.Cascade);

        // User -> Transaction: prevent deleting a user from cascading through their created transactions
        modelBuilder.Entity<Transaction>()
            .HasOne(t => t.CreatedByUser)
            .WithMany(u => u.CreatedTransactions)
            .HasForeignKey(t => t.CreatedByUserId)
            .OnDelete(DeleteBehavior.NoAction);

        // Category -> Transaction: prevent cascade through this relationship
        modelBuilder.Entity<Transaction>()
            .HasOne(t => t.Category) // each transaction has one category
            .WithMany(c => c.Transactions) // One category can be associated with many transactions
            .HasForeignKey(t => t.CategoryId) // CategoryId identifies the referenced category.
            .OnDelete(DeleteBehavior.NoAction);
        
        modelBuilder.Entity<Transaction>()
            .Property(i => i.RowVersion)
            .IsRowVersion();

        // Workspace -> SavingGoal: deleting a workspace deletes its saving goals
        modelBuilder.Entity<SavingGoal>()
            .HasOne(s => s.Workspace)
            .WithMany(w => w.SavingGoals)
            .HasForeignKey(s => s.WorkspaceId)
            .OnDelete(DeleteBehavior.Cascade);

        // User -> SavingGoal: prevent deleting a user from cascading through their created saving goals
        modelBuilder.Entity<SavingGoal>()
            .HasOne(s => s.CreatedByUser)
            .WithMany(u => u.CreatedSavingGoals)
            .HasForeignKey(s => s.CreatedByUserId)
            .OnDelete(DeleteBehavior.NoAction);


        // User -> SavingGoalContribution: prevent a second cascade path through the user
        modelBuilder.Entity<SavingGoalContribution>()
            .HasOne(c => c.CreatedByUser)
            .WithMany(u => u.Contributions)
            .HasForeignKey(c => c.CreatedByUserId)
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
            
        modelBuilder.Entity<SavingGoal>()
            .HasIndex(sg => new { sg.WorkspaceId, sg.Name })
            .IsUnique();

        // This property is a concurrency token.
        // SQL Server generates its value.
        // EF Core should include its original value when updating the row.
        // If the row has changed since it was loaded, the update should fail.
        modelBuilder.Entity<SavingGoal>()
            .Property(s => s.RowVersion)
            .IsRowVersion();

        // Workspace -> Budget: deleting a workspace deletes its budgets
        modelBuilder.Entity<Budget>()
            .HasOne(b => b.Workspace)
            .WithMany(w => w.Budgets)
            .HasForeignKey(b => b.WorkspaceId)
            .OnDelete(DeleteBehavior.Cascade);

        // Category -> Budget: prevent deleting a category that is used by a budget
        modelBuilder.Entity<Budget>()
            .HasOne(b => b.Category)
            .WithMany(c => c.Budgets)
            .HasForeignKey(b => b.CategoryId)
            .OnDelete(DeleteBehavior.NoAction);

        // User -> Budget: prevent deleting a user from cascading through their budgets
        modelBuilder.Entity<Budget>()
            .HasOne(b => b.CreatedByUser)
            .WithMany(u => u.CreatedBudgets)
            .HasForeignKey(b => b.CreatedByUserId)
            .OnDelete(DeleteBehavior.NoAction);

        // Configure the MonthlyLimit column.
        modelBuilder.Entity<Budget>()
            .Property(b => b.MonthlyLimit)
            .HasPrecision(18, 2);  

        // A database constraint protects against the race condition, 
        // although the endpoint have checks but the requests can 
        // arrive at the same time and therefore bypass them
        modelBuilder.Entity<Budget>()
            .HasIndex(b => new { b.WorkspaceId, b.CategoryId, b.Date })
            .IsUnique();  

        modelBuilder.Entity<Budget>()
            .Property(b => b.RowVersion)
            .IsRowVersion(); 

        modelBuilder.Entity<Notification>()
            .HasOne(n => n.RecipientUser)
            .WithMany(u => u.ReceivedNotifications)
            .HasForeignKey(n => n.RecipientUserId)
            .OnDelete(DeleteBehavior.NoAction);

        modelBuilder.Entity<Notification>()
            .HasOne(n => n.ActorUser)
            .WithMany(u => u.SentNotifications)
            .HasForeignKey(n => n.ActorUserId)
            .OnDelete(DeleteBehavior.NoAction);

        modelBuilder.Entity<Notification>()
            .Property(n => n.RowVersion)
            .IsRowVersion(); 
                               
        modelBuilder.Entity<BackupNamespaceState>(entity =>
        {
            entity.ToTable("BackupNamespaceStates");
            entity.Property(state => state.Id).ValueGeneratedNever();
            entity.Property(state => state.KeyVerifier).HasMaxLength(64).IsRequired();
        });

		modelBuilder.Entity<ImportedRecordMapping>(entity =>
		{
            entity.ToTable("ImportedRecordMappings", table =>
                table.HasCheckConstraint("CK_ImportedRecordMappings_SourceNamespaceHmacV1", """
                    DATALENGTH(SourceNamespace) = 144
                    AND LEFT(SourceNamespace, 8) COLLATE Latin1_General_100_BIN2 = N'hmac-v1:'
                    AND SUBSTRING(SourceNamespace, 9, 64) COLLATE Latin1_General_100_BIN2 NOT LIKE N'%[^0-9A-F]%'
                    """));

			entity.HasKey(m => m.Id);

			entity.Property(m => m.UserId)
				.IsRequired()
				.HasMaxLength(450);

			entity.Property(m => m.SourceNamespace)
				.IsRequired()
				.HasMaxLength(450);

			entity.Property(m => m.EntityType)// Store the type of imported record, such as a transaction or saving goal.
				.IsRequired()
				.HasMaxLength(50);

			entity.Property(m => m.ContentHash)// Store a fingerprint of the record to help detect changes in its data.
				.IsRequired()
				.HasMaxLength(64);

    		// Prevent the same record from the same source from being tracked twice for one user.
			entity.HasIndex(m => new
			{
				m.UserId,
				m.SourceNamespace,
				m.EntityType,
				m.SourceRecordId
			}).IsUnique();
		});
    }
}

// Delete behavior: deleting a workspace deletes its financial records and memberships. 
// Deleting a user does not automatically delete financial records they created.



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

