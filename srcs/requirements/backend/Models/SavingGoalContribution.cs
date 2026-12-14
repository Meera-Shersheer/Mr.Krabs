namespace backend.Models;

public class SavingGoalContribution
{
    public int Id { get; set; }
    public int SavingGoalId { get; set; }
    public SavingGoal SavingGoal { get; set; } = null!;
    public string? CreatedByUserId { get; set; }
    public ApplicationUser? CreatedByUser { get; set; }
    public decimal Amount { get; set; }
    public DateOnly Date { get; set; }
}
