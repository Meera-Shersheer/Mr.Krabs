using backend.Models;

namespace backend.Dtos;

public class WorkspaceDto
{
    public int Id { get; set; }

    public required string Name { get; set; }

    public WorkspaceType Type { get; set; }

    public bool IsOwner { get; set; }

    public DateTime CreatedAt { get; set; }

    public byte[] RowVersion { get; set; } = null!;

}