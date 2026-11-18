using backend.Models;

namespace backend.Dtos;

public class WorkspaceInvitationDto
{
    public int Id { get; set; }
    public int WorkspaceId { get; set; }
    public required string WorkspaceName { get; set; }
    public required string InviterUserId { get; set; }
    public required string InviterName { get; set; }
    public required string InviteeEmail { get; set; }
    public InvitationStatus Status { get; set; }
    public DateTime CreatedAt { get; set; }
    public required byte[] RowVersion { get; set; }
}