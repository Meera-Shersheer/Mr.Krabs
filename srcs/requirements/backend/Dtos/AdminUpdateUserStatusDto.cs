using System.ComponentModel.DataAnnotations;

namespace backend.Dtos;

public class AdminUpdateUserStatusDto
{
    [Required]
    public required string Status { get; set; }
}
