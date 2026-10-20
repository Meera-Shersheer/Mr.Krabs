using System;

namespace backend.Models;

public class Budget
{
    public int Id {get; set;}
    public int ApplicationUserId {get; set;}
    public ApplicationUser? User {get; set;} // navigation property
    // public int UserId {get; set;}
    // public User? User {get; set;} // navigation property
    public int CategoryId {get; set;}
    public Category? Category {get; set;} // navigation property
    public decimal MonthlyLimit {get; set;}
    public DateOnly Date {get; set;} // month/year
}
