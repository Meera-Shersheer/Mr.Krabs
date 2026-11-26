using System.ComponentModel.DataAnnotations;

namespace backend.Dtos;

/// <summary>Payload for resetting a password with an emailed reset token.</summary>
public class ResetPasswordDto
{
    [Required]
    [EmailAddress]
    public required string Email { get; set; }

    [Required]
    public required string Token { get; set; }

    [Required]
    public required string NewPassword { get; set; }
}
