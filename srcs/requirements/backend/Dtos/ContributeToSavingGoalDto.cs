using System.ComponentModel.DataAnnotations;

namespace backend.Dtos;

public class ContributeToSavingGoalDto
{
    [Range(typeof(decimal), "0.01", "1000000000")]
    public decimal Amount {get; set;}

    public DateOnly Date { get; set; }

}
