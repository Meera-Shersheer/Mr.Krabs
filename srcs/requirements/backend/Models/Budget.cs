
namespace backend.Models;

public class Budget
{
    public int Id {get; set;}
    public int CategoryId {get; set;}
    public Category Category {get; set;} = null!;  // navigation property
    public decimal MonthlyLimit {get; set;}
    public DateOnly Date {get; set;} // month/year
    public int WorkspaceId { get; set; }
    public Workspace Workspace { get; set; } = null!;
    public string CreatedByUserId { get; set; } = string.Empty;
    public ApplicationUser CreatedByUser { get; set; } = null!; 
    public byte[] RowVersion { get; set; } = null!;
   
}
