
namespace backend.Dtos;

public class CreateWorkspaceInvitationDto
{
    public int WorkspaceId { get; set; }
    public string InviteeEmail { get; set; } = string.Empty;
}
