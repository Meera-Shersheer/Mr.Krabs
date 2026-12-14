using System.ComponentModel.DataAnnotations;

namespace backend.Dtos;

public class UpdateSavingGoalDto
{
    [Required]
    [StringLength(100, MinimumLength = 2)]
    public required string Name { get; set; }

    [Range(typeof(decimal), "0.01", "1000000000")]
    public decimal TargetAmount { get; set; }
    public required byte[] RowVersion { get; set; }

}