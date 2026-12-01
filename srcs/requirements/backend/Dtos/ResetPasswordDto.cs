using System.ComponentModel.DataAnnotations;

namespace backend.Dtos;

/// <summary>Payload for resetting a password with an emailed reset token.</summary>
public class ResetPasswordDto
{
    [Required]
    [EmailAddress]
    public required string Email { get; set; }

    [Required]
    [StringLength(4096)]
    public required string Token { get; set; }

    [Required]
    [StringLength(100, MinimumLength = 8)]
    public required string NewPassword { get; set; }
}
