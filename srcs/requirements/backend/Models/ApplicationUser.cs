using Microsoft.AspNetCore.Identity;

namespace backend.Models;

// ident
public class ApplicationUser : IdentityUser
{
    public string? FullName { get; set; }

    // one to many relationships
    // Transactions owned by this user
    public ICollection<Transaction> Transactions { get; set; }
        = new List<Transaction>();

    // Categories owned by this user
    public ICollection<Category> Categories { get; set; }
        = new List<Category>();

    // Saving goals owned by this user
    public ICollection<SavingGoal> SavingGoals { get; set; }
        = new List<SavingGoal>();

    // Goals this user participates in
    public ICollection<UserSavingGoal> UserSavingGoals { get; set; }
        = new List<UserSavingGoal>();

    // Contributions made by this user
    public ICollection<SavingGoalContribution> Contributions { get; set; }
        = new List<SavingGoalContribution>();  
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