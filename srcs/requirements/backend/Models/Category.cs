namespace backend.Models;

public class Category
{
    public int Id {get; set;}
    public required string Name {get; set;}
    public int ApplicationUserId {get; set;}
	public ApplicationUser? User {get; set;} // navigation property
    // public int UserId {get; set;}
	// public User? User {get; set;} // navigation property
}
