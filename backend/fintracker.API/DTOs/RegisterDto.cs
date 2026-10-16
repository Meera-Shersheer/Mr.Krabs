using fintracker.Core.Entities;
using Microsoft.AspNetCore.Mvc;

public class CreateItemDto
{
    public required string Email { get; set; }
    public required string Password { get; set; }
}


