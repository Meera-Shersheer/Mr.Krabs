namespace backend.Models;

public class Category
{
    public int Id {get; set;}
    public string? Name {get; set;}
    public int ApplicationUserId {get; set;}
	public ApplicationUser? User {get; set;} // navigation property
}
