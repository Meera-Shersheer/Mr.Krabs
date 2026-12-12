using Microsoft.AspNetCore.Identity;

namespace backend.Models;

// ident
public class ApplicationUser : IdentityUser
{
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? LastActiveAt { get; set; }

    public string FullName { get; set; } = string.Empty;

    // all the Workspaces the user is a member of
    public ICollection<WorkspaceMember> WorkspaceMemberships { get; set; }
        = new List<WorkspaceMember>();

    // all the invitations the user sent in all workspaces
    public ICollection<WorkspaceInvitation> SentWorkspaceInvitations { get; set; }
        = new List<WorkspaceInvitation>();

    // all the Transactions, Categories, SavingGoals, Contributions, Budgets
    // the user created in all the workspaces
    public ICollection<Transaction> CreatedTransactions { get; set; }
        = new List<Transaction>();

    public ICollection<Category> CreatedCategories { get; set; }
        = new List<Category>();

    public ICollection<SavingGoal> CreatedSavingGoals { get; set; }
        = new List<SavingGoal>();

    public ICollection<SavingGoalContribution> Contributions { get; set; }
        = new List<SavingGoalContribution>();

    public ICollection<Budget> CreatedBudgets { get; set; }
        = new List<Budget>();

    public ICollection<Notification> ReceivedNotifications { get; set; }
        = new List<Notification>();

    public ICollection<Notification> SentNotifications { get; set; }
        = new List<Notification>();
    // A cryptographically secure random string
	// used to issue new JWTs without requiring the user to log in again.
    // Unlike the JWT (which is stateless),
	// this must be stored in SQL Server (Stateful)
	// to be validated against the client's request.

	 // SHA-256 hash of the current refresh credential, stored as hex.
    public string? RefreshToken { get; set; }
    // The absolute UTC time when the refresh token expires.
	// Always uses DateTime.UtcNow to prevent timezone offset bugs in SQL Server.
    public DateTime RefreshTokenExpiryTime { get; set; }
}

// Identity provides standard properties such as:
// Property	Purpose
// Id	                Unique user identifier, normally a string with the default Identity user type
// UserName	            Login username
// Email	            Email address
// PasswordHash 	    Password hash, not the original password
// EmailConfirmed	    Whether the email has been confirmed
// PhoneNumber	        Phone number, if provided
// PhoneNumberConfirmed	Whether the phone number has been confirmed
// TwoFactorEnabled	    Whether Identity's two-factor authentication feature is enabled for the account
// SecurityStamp	    Security-related value used to detect certain account credential or security changes
// AccessFailedCount	Failed access attempts tracked by Identity
