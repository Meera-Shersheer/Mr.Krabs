using System.ComponentModel.DataAnnotations;

namespace backend.Dtos;

public class ConfirmEmailDto
{
    [Required]
    public required string UserId { get; set; }

    [Required]
    [StringLength(4096)]
    public required string Token { get; set; }
}
