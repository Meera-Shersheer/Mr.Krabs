
namespace backend.Models;

public class Transaction
{
    public int Id {get; set;} // The database generates Id
    public required string Name {get; set;} // description
	public required string ApplicationUserId {get; set;}
	public required ApplicationUser ApplicationUser {get; set;} // navigation property
	public int CategoryId {get; set;}
	required public Category Category {get; set;} // navigation property
	public decimal Amount {get; set;}
	public DateOnly Date {get; set;}
	public required string Type {get; set;} // (income, expense)

}
