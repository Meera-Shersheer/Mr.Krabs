using System;

namespace backend.Models;

public class UserSavingGoal // a junction table
{
    public int Id {get; set;}
    public int ApplicationUserId {get; set;}
    public ApplicationUser? User {get; set;} // navigation property
    // public int UserId {get; set;}
    // public User? User {get; set;} // navigation property
    public int SavingGoalId {get; set;}
    public SavingGoal? SavingGoal {get; set;} // navigation property
    public int UserType {get; set;} // owner or member

}
