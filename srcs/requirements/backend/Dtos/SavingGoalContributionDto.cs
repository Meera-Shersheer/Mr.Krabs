namespace backend.Dtos;

public class SavingGoalContributionDto
{
    public int Id { get; set; }
    public int SavingGoalId { get; set; }
    public required string? CreatedByUserId { get; set; }
    public required string CreatedByUserName { get; set; }
    public decimal Amount { get; set; }
    public DateOnly Date { get; set; }
}