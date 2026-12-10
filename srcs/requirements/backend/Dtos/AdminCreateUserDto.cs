namespace backend.Dtos;

public class AdminCreateUserDto : CreateUserDto
{
    public string Role { get; set; } = "User";
}
