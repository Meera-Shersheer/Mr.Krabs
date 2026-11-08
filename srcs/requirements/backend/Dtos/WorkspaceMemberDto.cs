using backend.Models;

namespace backend.Dtos;

public class WorkspaceMemberDto
{
    public int Id { get; set; }

    public int WorkspaceId { get; set; }

    public string UserId { get; set; } = string.Empty;

    public WorkspaceRole Role { get; set; }

    public DateTime JoinedAt { get; set; }
}
