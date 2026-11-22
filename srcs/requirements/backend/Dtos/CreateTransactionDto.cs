using System.ComponentModel.DataAnnotations;
using backend.Models;

namespace backend.Dtos;

public class CreateTransactionDto
{
    [Required]
    [StringLength(100, MinimumLength = 2)]
    public required string Name { get; set; }

    [Required]
    [StringLength(100, MinimumLength = 2)]
    public required string CategoryName { get; set; }

    [Range(typeof(decimal), "0.01", "1000000")]
    public decimal Amount { get; set; }

    [Required]
    public required DateOnly Date { get; set; }

    [Required]
    [EnumDataType(typeof(TransactionType))]
    public required TransactionType Type { get; set; }

    [Required]
    public string TimeZoneId { get; set; } = string.Empty;
}


// required helps ensure C# callers initialize the property, 
// while [Required] provides a runtime validation rule for frameworks such as ASP.NET Core.

