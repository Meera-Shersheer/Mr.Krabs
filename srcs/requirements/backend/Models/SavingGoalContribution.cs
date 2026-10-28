using System;

namespace backend.Models;

public class SavingGoalContribution
{
    public int Id {get; set;}
    public int ApplicationUserId {get; set;}
    public required ApplicationUser User {get; set;} // navigation property
    public int SavingGoalId {get; set;}
    public required SavingGoal SavingGoal {get; set;} // navigation property
    public decimal Amount {get; set;}
    public DateOnly Date {get; set;}
}
