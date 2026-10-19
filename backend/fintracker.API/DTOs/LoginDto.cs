using fintracker.API.Entities;
using Microsoft.AspNetCore.Mvc;

public class LoginDto
{
    public required string Email { get; set; }
    public required string Password { get; set; }
}


