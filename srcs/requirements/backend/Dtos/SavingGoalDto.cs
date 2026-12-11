namespace backend.Dtos;

public class SavingGoalDto
{
    public int Id { get; set; }
    public required string Name { get; set; }
    public decimal TargetAmount { get; set; }
    public decimal SavedAmount { get; set; }
    public required string? CreatedByUserId { get; set; }
    public required byte[] RowVersion { get; set; }

}