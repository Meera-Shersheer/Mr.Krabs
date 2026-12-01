using System.ComponentModel.DataAnnotations;

namespace backend.Dtos;
//  coming from the frontend 
public class LoginDto
{
    [Required]
    [EmailAddress]
    public required string Email { get; set; }
    [Required]
    public required string Password { get; set; }
}


