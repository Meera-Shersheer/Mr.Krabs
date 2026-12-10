namespace backend.Dtos;

internal sealed record AdminUserExportRowDto(
    string UserId,
    string Name,
    string? Email,
    string Role,
    int WorkspaceCount,
    int SharedGoalCount);
