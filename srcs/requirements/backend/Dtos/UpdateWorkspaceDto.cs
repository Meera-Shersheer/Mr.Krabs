
using System.ComponentModel.DataAnnotations;

namespace backend.Dtos;

public class UpdateWorkspaceDto
{
    [Required]
    [StringLength(100)]
    public string Name { get; set; } = string.Empty;
}
