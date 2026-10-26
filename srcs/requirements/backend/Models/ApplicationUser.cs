using Microsoft.AspNetCore.Identity;

namespace backend.Models;

// ident
public class ApplicationUser : IdentityUser
{
    public string? FullName { get; set; }
}
