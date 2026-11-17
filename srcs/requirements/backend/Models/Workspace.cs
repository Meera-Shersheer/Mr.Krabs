
using System.ComponentModel.DataAnnotations;

namespace backend.Models;

public enum WorkspaceType
{
    Personal,
    Organization
}

public class Workspace
{
    public byte[] RowVersion { get; set; } = null!;

    public int Id { get; set; }

    public required string Name { get; set; }

    public WorkspaceType Type { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    // Members
    public ICollection<WorkspaceMember> Members { get; set; }
        = new List<WorkspaceMember>();

    // Financial data
    public ICollection<Transaction> Transactions { get; set; }
        = new List<Transaction>();

    public ICollection<Category> Categories { get; set; }
        = new List<Category>();

    public ICollection<SavingGoal> SavingGoals { get; set; }
        = new List<SavingGoal>();

    public ICollection<Budget> Budgets { get; set; }
        = new List<Budget>();

    // Invitations
    public ICollection<WorkspaceInvitation> Invitations { get; set; }
        = new List<WorkspaceInvitation>();
}
