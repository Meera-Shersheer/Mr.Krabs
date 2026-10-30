using System;

namespace backend.Dtos;

public class SavingGoalDto
{
    public int Id {get; set;}
    public required string Name {get; set;}
    public decimal TargetAmount {get; set;}
    public decimal SavedAmount {get; set;}
    public bool IsShared { get; set; }
    public bool IsOwner { get; set; }
}
