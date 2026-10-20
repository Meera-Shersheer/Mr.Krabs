using System;

namespace backend.Models;

public class Transaction
{
    public int Id {get; set;}
    public string? Name {get; set;} // description
	public int ApplicationUserId {get; set;}
	public ApplicationUser? User {get; set;} // navigation property
	// public int UserId {get; set;}
	// public User? User {get; set;} // navigation property
	public int CategoryId {get; set;}
	public Category? Category {get; set;} // navigation property
	public decimal Amount {get; set;}
	public DateOnly Data {get; set;}
	public string? Type {get; set;} // (income, expense)

}
