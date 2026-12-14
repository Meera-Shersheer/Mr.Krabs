using System.ComponentModel.DataAnnotations;

namespace backend.Dtos;

public class UpdateBudgetDto
{
    [Required]
    [StringLength(100, MinimumLength = 2)]
    public required string CategoryName { get; set; }

    [Range(typeof(decimal), "0.01", "1000000")]
    public decimal MonthlyLimit { get; set; }

    public DateOnly Date { get; set; }

    public required byte[] RowVersion { get; set; }

}