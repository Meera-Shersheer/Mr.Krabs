using System.ComponentModel.DataAnnotations;

namespace backend.Dtos;

public sealed class AdminCreateUserDto
{
    [Required]
    [StringLength(100)]
    public required string FullName { get; set; }

    [Required]
    [EmailAddress]
    [RegularExpression(@"^[^@\s]+@(?:[^.@\s]+\.)+[^.@\s]+$", ErrorMessage = "Enter a valid email address.")]
    [StringLength(256)]
    public required string Email { get; set; }

    public string Role { get; set; } = "User";
}

public sealed record AdminCreateUserResponseDto(AdminUserDto User, bool SetupEmailSent);
