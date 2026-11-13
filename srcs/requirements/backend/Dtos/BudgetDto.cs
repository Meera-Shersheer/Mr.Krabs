
namespace backend.Dtos;

public class BudgetDto
{
    public int Id { get; set; }
    public int CategoryId { get; set; }
    public required string CategoryName { get; set; }
    public decimal MonthlyLimit { get; set; }
    public decimal AmountSpent { get; set; }
    public decimal RemainingAmount { get; set; }
}
