using System.ComponentModel.DataAnnotations;
using backend.Models;

namespace backend.Dtos;

public class UpdateTransactionDto
{
    [Required]
    [StringLength(100, MinimumLength = 2)]
    public required string Name { get; set; }

    [Required]
    [StringLength(100, MinimumLength = 2)]
    public required string CategoryName { get; set; }

    [Range(typeof(decimal), "0.01", "1000000")]
    public decimal Amount { get; set; }

    public DateOnly Date { get; set; }

    [EnumDataType(typeof(TransactionType))]
    public TransactionType Type { get; set; }

    [Required]
    public string TimeZoneId { get; set; } = string.Empty;

    public required byte[] RowVersion { get; set; }
}