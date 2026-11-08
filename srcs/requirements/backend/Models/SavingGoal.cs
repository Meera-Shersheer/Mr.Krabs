
namespace backend.Models;

public class SavingGoal
{
    public int Id { get; set; }

    public string Name { get; set; } = string.Empty;

    public decimal TargetAmount { get; set; }

    public decimal SavedAmount { get; set; }

    // Workspace
    public int WorkspaceId { get; set; }
    public Workspace Workspace { get; set; } = null!;

    // Creator
    public string CreatedByUserId { get; set; } = string.Empty;
    public ApplicationUser CreatedByUser { get; set; } = null!;

    // SQL Server automatically changes it whenever the row is updated. You don't manually increment it
    public byte[] RowVersion { get; set; } = null!;

    // Contributions
    public ICollection<SavingGoalContribution> Contributions { get; set; }
        = new List<SavingGoalContribution>();
}


