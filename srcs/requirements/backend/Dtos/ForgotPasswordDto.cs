using System.ComponentModel.DataAnnotations;

namespace backend.Dtos;

public class ForgotPasswordDto
{
    [Required]
    [EmailAddress]
    public required string Email { get; set; }
}
