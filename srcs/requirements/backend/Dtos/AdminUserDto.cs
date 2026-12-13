namespace backend.Dtos;

public sealed record AdminUserDto(
    string UserId,
    string Name,
    string? Email,
    string Role,
    string AccountStatus,
    DateTime CreatedAt,
    DateTime? LastActiveAt,
    int WorkspaceCount,
    int SharedGoalCount,
    bool EmailConfirmed,
    bool TwoFactorEnabled);
