namespace backend.Models;

public class SavingGoalContribution
{
    public int Id { get; set; }

    public int SavingGoalId { get; set; }
    public SavingGoal SavingGoal { get; set; } = null!;

    public string ApplicationUserId { get; set; } = string.Empty;
    public ApplicationUser ApplicationUser { get; set; } = null!;

    public decimal Amount { get; set; }

    public DateOnly Date { get; set; }
}
