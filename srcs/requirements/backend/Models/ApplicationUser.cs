// using System;

// namespace backend.Models;

// public class User
// {
//     public int Id {get; set;}
//     public string? Name {get; set;}
// 	public string? Email {get; set;}
// 	public string? Password {get; set;}
// 	public int RoleId {get; set;}

// 	// this is a navigation property. It lets EF Core access the associated role object
// 	// it can be removed but it makes working with related data easier.
// 	public Role? Role {get; set;}
// }

using Microsoft.AspNetCore.Identity;

namespace backend.Models;

// ident
public class ApplicationUser : IdentityUser
{
    public string? FullName { get; set; }
    // A cryptographically secure random string
	// used to issue new JWTs without requiring the user to log in again.
    // Unlike the JWT (which is stateless),
	// this must be stored in SQL Server (Stateful)
	// to be validated against the client's request.

	 // SHA-256 hash of the current refresh credential, stored as hex.
    public string? RefreshToken { get; set; }
    // The absolute UTC time when the refresh token expires.
	// Always uses DateTime.UtcNow to prevent timezone offset bugs in SQL Server.
    public DateTime RefreshTokenExpiryTime { get; set; }
}
