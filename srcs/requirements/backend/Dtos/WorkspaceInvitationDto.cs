using backend.Models;

namespace backend.Dtos;

public class WorkspaceInvitationDto
{
    public int Id { get; set; }
    public int WorkspaceId { get; set; }
    public string WorkspaceName { get; set; } = string.Empty;
    public string InviterUserId { get; set; } = string.Empty;
    public string InviterName { get; set; } = string.Empty;    
    public string InviteeEmail { get; set; } = string.Empty;
    public InvitationStatus Status { get; set; }
    public DateTime CreatedAt { get; set; }
}
