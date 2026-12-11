namespace backend.Models;

public class Category
{
    public int Id { get; set; }

    public string Name { get; set; } = string.Empty;

    public int WorkspaceId { get; set; }
    public Workspace Workspace { get; set; } = null!;

    public string? CreatedByUserId { get; set; }
    public ApplicationUser? CreatedByUser { get; set; }
    public byte[] RowVersion { get; set; } = null!;

    public ICollection<Transaction> Transactions { get; set; }
        = new List<Transaction>();
    public ICollection<Budget> Budgets { get; set; }
        = new List<Budget>();
}