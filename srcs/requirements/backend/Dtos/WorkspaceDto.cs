
using backend.Models;
namespace backend.Dtos;

public class WorkspaceDto
{
    public int Id { get; set; }

    public string Name { get; set; } = string.Empty;

    public WorkspaceType Type { get; set; }

    public DateTime CreatedAt { get; set; }
}
