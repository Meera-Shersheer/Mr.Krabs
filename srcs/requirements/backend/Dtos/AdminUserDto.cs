namespace backend.Dtos;

public sealed record AdminUserDto(
    string UserId,
    string Name,
    string? Email,
    string Role,
    int WorkspaceCount,
    int SharedGoalCount);
