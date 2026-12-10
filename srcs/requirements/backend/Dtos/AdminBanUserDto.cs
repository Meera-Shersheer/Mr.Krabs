using System.ComponentModel.DataAnnotations;

namespace backend.Dtos;

public class AdminBanUserDto
{
    [Required]
    [StringLength(500)]
    public required string Reason { get; set; }
}
