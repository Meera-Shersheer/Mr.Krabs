using System.ComponentModel.DataAnnotations;

namespace backend.Dtos;

public class AdminTransferWorkspaceOwnershipDto
{
    [Required]
    public required string NewOwnerUserId { get; set; }
}
