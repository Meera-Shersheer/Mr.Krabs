namespace backend.Dtos;

// the Dto coming from the frontend
public class  UpdateTransactionDto
{
    public string? Name {get; set;} // description
    public string CategoryName { get; set; } = "";
	public decimal Amount {get; set;}
	public DateOnly Date {get; set;}
	public string? Type {get; set;} // (income, expense)
}
