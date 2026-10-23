using System.ComponentModel.DataAnnotations;

namespace backend.Dtos;

public class CreateTransactionDto
{
    [Required]
    [StringLength(100, MinimumLength = 2)]
    public required string Name { get; set; }

    [Range(1, int.MaxValue)]
    public int CategoryId { get; set; }

    [Range(typeof(decimal), "0.01", "1000000")]
    public decimal Amount { get; set; }

    [Required]
    public DateOnly Date { get; set; }

    [Required]
    [RegularExpression("^(income|expense)$",
        ErrorMessage = "Type must be income or expense.")]
    public required string Type { get; set; }
}


// required helps ensure C# callers initialize the property, 
// while [Required] provides a runtime validation rule for frameworks such as ASP.NET Core.

