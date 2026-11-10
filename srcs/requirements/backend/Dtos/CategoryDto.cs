using System;

namespace backend.Dtos;

public class CategoryDto
{
    public int Id {get; set;}
    public int WorkspaceId { get; set; }
    public string CreatedByUserId { get; set; } = string.Empty;
    public string Name {get; set;} = string.Empty;
}
