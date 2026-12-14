using System.ComponentModel.DataAnnotations;

namespace backend.Dtos;

public class AdminUpdateWorkspaceOwnershipSettingsDto
{
    public required bool Enabled { get; set; }

    [Range(1, int.MaxValue)]
    public required int InactivityDays { get; set; }

    [Required]
    [MinLength(8)]
    [MaxLength(8)]
    public required byte[] RowVersion { get; set; }
}
