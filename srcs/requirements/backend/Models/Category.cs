using System;

namespace backend.Models;

public class Category
{
    public int Id {get; set;}
    required public string Name {get; set;}
    public int UserId {get; set;}
	public User? User {get; set;} // navigation property
}
