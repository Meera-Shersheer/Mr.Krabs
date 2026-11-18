using backend.Models;

namespace backend.Dtos;

public class WorkspaceMemberDto
{
    public int Id { get; set; }

    public int WorkspaceId { get; set; }

    public required string UserId { get; set; }

    public required string Name { get; set; }

    public required string Email { get; set; }

    public WorkspaceRole Role { get; set; }

    public DateTime JoinedAt { get; set; }
    public required byte[] RowVersion { get; set; }
}