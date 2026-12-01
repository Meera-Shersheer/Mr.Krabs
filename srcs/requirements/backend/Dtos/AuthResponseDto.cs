namespace backend.Dtos;


//  sent to the frontend
public record class AuthResponseDto
{
	public required string Token {get; init;}
	public required string Id {get; init;}
	public required string RefreshToken { get; init; }
	public required string Email {get; init;}
	public required string Username {get; init;}
	public IList<string> Roles { get; init; } = [];
}
