
namespace backend.Models;


// WorkspaceMember is a junction table that connects two entities (Workspace, ApplicationUser)
// whose relationship is many-to-many with additional properties for the members

public enum WorkspaceRole
{
    Owner,
    Member
}

public class WorkspaceMember
{
    public int Id { get; set; }
    public int WorkspaceId { get; set; }
    public Workspace Workspace { get; set; } = null!;

    public required string UserId { get; set; }
    public ApplicationUser User { get; set; } = null!;

    public WorkspaceRole Role { get; set; }

    public DateTime JoinedAt { get; set; } = DateTime.UtcNow;
    public byte[] RowVersion { get; set; } = null!;
}
