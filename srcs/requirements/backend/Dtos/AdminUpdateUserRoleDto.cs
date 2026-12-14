using System.ComponentModel.DataAnnotations;

namespace backend.Dtos;

public class AdminUpdateUserRoleDto
{
    [Required]
    public required string Role { get; set; }
}
