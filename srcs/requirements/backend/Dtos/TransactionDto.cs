using System;

namespace backend.Dtos;

// the Dto the backend sends to the frontend
public class TransactionDto
{
    public int Id {get; set;} // The database generates the Id, The frontend needs those IDs to identify individual transactions.
    public string? Name {get; set;} // description
	public int CategoryId {get; set;}
    public string CategoryName { get; set; } = "";
	public decimal Amount {get; set;}
	public DateOnly Date {get; set;}
	public string? Type {get; set;} // (income, expense)
}
