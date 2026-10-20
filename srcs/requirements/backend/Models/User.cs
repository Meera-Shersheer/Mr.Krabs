using System;
using Microsoft.AspNetCore.Identity;

namespace backend.Models;

public class User: IdentityUser
{

}

// ASP.NET Core Identity's default user IDs are strings, typically generated as GUIDs. 
// You can also configure Identity to use integer IDs
