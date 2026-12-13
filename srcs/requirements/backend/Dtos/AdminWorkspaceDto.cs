using backend.Models;

namespace backend.Dtos;

public class AdminWorkspaceDto
{
    public int Id { get; set; }
    public required string Name { get; set; }
    public WorkspaceType Type { get; set; }
    public DateTime CreatedAt { get; set; }
    public int MemberCount { get; set; }
    public int ActiveSharedGoals { get; set; }
    public AdminWorkspaceOwnerDto? Owner { get; set; }
}

public sealed record AdminWorkspaceOwnerDto(string UserId, string Name);

public sealed record AdminWorkspaceDetailsDto(AdminWorkspaceDto Workspace, IReadOnlyList<AdminWorkspaceMemberDto> Members);

public class AdminWorkspaceMemberDto
{
    public required string UserId { get; set; }
    public required string Name { get; set; }
    public WorkspaceRole Role { get; set; }
    public DateTime JoinedAt { get; set; }
    public decimal ParticipationPercentage { get; set; }
}
