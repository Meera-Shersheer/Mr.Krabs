using System;

namespace backend.Models;

public class SavingGoal
{
    public int Id {get; set;}
    public required string Name {get; set;}
    public decimal TargetAmount {get; set;}
    public decimal SavedAmount {get; set;}

}

// owner id?