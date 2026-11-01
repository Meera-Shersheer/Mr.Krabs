namespace backend.Dtos;

public class SavingGoalContributionDto
{
    public int Id { get; set; }
    public required string UserId { get; set; }
    public required string ContributorName { get; set; }
    public decimal Amount { get; set; }
    public DateOnly Date { get; set; }
}