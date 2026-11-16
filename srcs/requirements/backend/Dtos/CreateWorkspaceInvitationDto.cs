using System.ComponentModel.DataAnnotations;

namespace backend.Dtos;

public class CreateWorkspaceInvitationDto
{
    [Required]
    [EmailAddress]
    [StringLength(256)]
    public required string InviteeEmail { get; set; }
}