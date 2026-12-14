
namespace backend.Dtos;

public class CategoryDto
{
    public int Id {get; set;}
    public int WorkspaceId { get; set; }
    public required string? CreatedByUserId { get; set; }
    public required string Name {get; set;}
    public required byte[] RowVersion { get; set; }

}
