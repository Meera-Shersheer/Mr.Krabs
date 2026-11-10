using System;
using backend.Models;

namespace backend.Dtos;

// the Dto the backend sends to the frontend
public class TransactionDto
{
    public int Id {get; set;} // The database generates the Id, The frontend needs those IDs to identify individual transactions.
    public string Name {get; set;} = string.Empty; // description
	public decimal Amount {get; set;}
	public DateOnly Date {get; set;}
	public TransactionType Type {get; set;} // (income, expense)
	public int WorkspaceId { get; set; }
	public int CategoryId {get; set;}
    public string CategoryName { get; set; } = "";
	public string CreatedByUserId { get; set; } = string.Empty;
}
