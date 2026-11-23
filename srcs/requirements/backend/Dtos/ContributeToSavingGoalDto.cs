using System.ComponentModel.DataAnnotations;

namespace backend.Dtos;

public class ContributeToSavingGoalDto
{
    [Range(typeof(decimal), "0.01", "1000000000")]
    public required decimal Amount {get; set;}

    [Required]
    public required DateOnly Date { get; set; }

    [Required]
    public required string TimeZoneId { get; set; }
}
