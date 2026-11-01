using System;

namespace backend.Models;

public class SavingGoalContribution
{
    public int Id {get; set;}
    public required string ApplicationUserId {get; set;}
    public required ApplicationUser ApplicationUser {get; set;} // navigation property
    public int SavingGoalId {get; set;}
    public required SavingGoal SavingGoal {get; set;} // navigation property
    public decimal Amount {get; set;}
    public DateOnly Date {get; set;}
}
