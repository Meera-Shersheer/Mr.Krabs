
namespace backend.Models;

public enum TransactionType
{
    Income,
    Expense
}
public class Transaction
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public decimal Amount { get; set; }
    public DateOnly Date { get; set; } // the date entered by the user
    public TransactionType Type { get; set; }
    //  which workspace owns this transaction
    public int WorkspaceId { get; set; }
    public Workspace Workspace { get; set; } = null!;
    // Category
    public int CategoryId { get; set; }
    public Category Category { get; set; } = null!;
    // who created this transaction
    public string CreatedByUserId { get; set; } = string.Empty;
    public ApplicationUser CreatedByUser { get; set; } = null!;
    public byte[] RowVersion { get; set; } = null!;
}
