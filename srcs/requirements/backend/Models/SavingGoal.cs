using System;

namespace backend.Models;

public class SavingGoal
{
    public int Id {get; set;}
    public required string Name {get; set;}
    public decimal TargetAmount {get; set;}
    public decimal SavedAmount {get; set;}
    public bool IsShared { get; set; } = false;
    public required string OwnerId { get; set; }
    public required ApplicationUser Owner { get; set; }    
    public ICollection<UserSavingGoal> UserSavingGoals { get; set; }
        = new List<UserSavingGoal>();
    public ICollection<SavingGoalContribution> Contributions { get; set; }
        = new List<SavingGoalContribution>();            
}

