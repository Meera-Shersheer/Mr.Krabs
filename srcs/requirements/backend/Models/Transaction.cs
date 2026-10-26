using System;

namespace backend.Models;

public class Transaction
{
    public int Id {get; set;} // The database generates Id
    public string? Name {get; set;} // description
	public int ApplicationUserId {get; set;}
	public ApplicationUser? User {get; set;} // navigation property
	// public int UserId {get; set;}
	// public User? User {get; set;} // navigation property
	public int CategoryId {get; set;}
	required public Category Category {get; set;} // navigation property
	public decimal Amount {get; set;}
	public DateOnly Date {get; set;}
	public string? Type {get; set;} // (income, expense)

}
