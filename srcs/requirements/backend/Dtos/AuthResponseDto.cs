namespace backend.Dtos;

public record class AuthResponseDto
{
	public required string Token {get; init;}
	public required string Id {get; init;}
	public required string Email {get; init;}
	public required string Username {get; init;}
}
