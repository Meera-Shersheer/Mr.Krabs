namespace backend.Models;

public class Category
{
    public int Id {get; set;}
    public required string Name {get; set;}
	public required string ApplicationUserId {get; set;}
	public required ApplicationUser ApplicationUser {get; set;} // navigation property
    public ICollection<Transaction> Transactions { get; set; }
        = new List<Transaction>();       
}
