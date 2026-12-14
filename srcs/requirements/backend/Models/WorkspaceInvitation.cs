
namespace backend.Models;

public enum InvitationStatus
{
    Pending,
    Accepted,
    Declined
}

public class WorkspaceInvitation
{
    public byte[] RowVersion { get; set; } = null!;
    public int Id { get; set; }

    public int WorkspaceId { get; set; }
    public Workspace Workspace { get; set; } = null!;

    public string InviterUserId { get; set; } = string.Empty;
    public ApplicationUser Inviter { get; set; } = null!;

    public string InviteeEmail { get; set; } = string.Empty;

    public InvitationStatus Status { get; set; }
        = InvitationStatus.Pending;

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
