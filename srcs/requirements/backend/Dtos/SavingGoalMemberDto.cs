using System;

namespace backend.Dtos;

public class SavingGoalMemberDto
{
    public required string UserId { get; set; }
    public required string Name { get; set; }
    public required string Email { get; set; }
    public bool IsOwner { get; set; }
}
