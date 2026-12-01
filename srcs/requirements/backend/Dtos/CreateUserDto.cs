using System.ComponentModel.DataAnnotations;

namespace backend.Dtos;

public class CreateUserDto
{
	[Required]
	[StringLength(100)]
	public required string FullName { get; set; }

	[Required]
	[EmailAddress]
	[RegularExpression(@"^[^@\s]+@(?:[^.@\s]+\.)+[^.@\s]+$", ErrorMessage = "Enter a valid email address.")]
	[StringLength(256)]
	public required string Email { get; set; }

	[Required]
	[StringLength(100, MinimumLength = 8)]
	public required string Password { get; set; }

}
