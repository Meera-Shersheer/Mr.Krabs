using System.ComponentModel.DataAnnotations;

namespace backend.Dtos;

public class CreateBudgetDto
{
    [Required]
    [StringLength(100, MinimumLength = 2)]
    public required string CategoryName { get; set; }

    [Range(typeof(decimal), "0.01", "1000000")]
    public required decimal MonthlyLimit { get; set; }

    [Required]
    public required DateOnly Date { get; set; }
}