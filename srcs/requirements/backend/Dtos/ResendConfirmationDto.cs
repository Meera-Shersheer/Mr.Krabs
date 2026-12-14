using System.ComponentModel.DataAnnotations;

namespace backend.Dtos;

public class ResendConfirmationDto
{
    [Required]
    [EmailAddress]
    public required string Email { get; set; }
}
