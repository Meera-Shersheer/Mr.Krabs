using System.ComponentModel.DataAnnotations;

namespace backend.Dtos;

public class AdminResetTwoFactorDto
{
    [Required]
    [StringLength(500)]
    public required string VerificationNote { get; set; }
}
