using System.ComponentModel.DataAnnotations;

namespace backend.Dtos;

// Coming from the frontend
public class LoginDto
{
    [Required]
    [EmailAddress]
    [StringLength(256)]
    public required string Email { get; set; }

    [Required]
    [StringLength(100, MinimumLength = 8)]
    public required string Password { get; set; }
}