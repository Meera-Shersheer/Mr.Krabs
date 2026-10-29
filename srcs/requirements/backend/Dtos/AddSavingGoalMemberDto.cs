using System.ComponentModel.DataAnnotations;

namespace backend.Dtos;

public class AddSavingGoalMemberDto
{
    [Required]
    [EmailAddress]
	public required string Email { get; set; }
}
