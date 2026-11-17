using System.ComponentModel.DataAnnotations;

namespace backend.Dtos;

public class UpdateWorkspaceDto
{
    [Required]
    [StringLength(100, MinimumLength = 2)]
    public required string Name { get; set; }
    public required byte[] RowVersion { get; set; }
}