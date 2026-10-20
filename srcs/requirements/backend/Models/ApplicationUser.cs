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
}
