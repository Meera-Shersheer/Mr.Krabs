using System.ComponentModel.DataAnnotations;

namespace backend.Dtos;

public class TokenRequestDto
{
    [Required]
    public required string AccessToken { get; set; }

    [Required]
    public required string RefreshToken { get; set; }
}
