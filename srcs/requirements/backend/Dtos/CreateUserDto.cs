using System.ComponentModel.DataAnnotations;

namespace backend.Dtos;

public class CreateUserDto
{
	[Required]
	[EmailAddress]
	[StringLength(256)]
	public required string Email { get; set; }

	[Required]
	[StringLength(100, MinimumLength = 8)]
	public required string Password { get; set; }

}


