using System.ComponentModel.DataAnnotations;

namespace backend.Dtos;

public class TokenRequestDto
{
    [Required]
    [StringLength(8192)]
    public required string AccessToken { get; set; }

    [Required]
    [StringLength(256)]
    public required string RefreshToken { get; set; }
}
