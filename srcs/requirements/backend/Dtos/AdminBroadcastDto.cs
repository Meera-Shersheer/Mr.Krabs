using System.ComponentModel.DataAnnotations;

namespace backend.Dtos;

public class AdminBroadcastDto
{
    [Required]
    public required string Audience { get; set; }

    [MaxLength(500)]
    public List<string?>? UserIds { get; set; }

    [Required]
    [StringLength(100)]
    public required string Title { get; set; }

    [Required]
    [StringLength(1000)]
    public required string Message { get; set; }

    [Required]
    public string Type { get; set; } = "Info";

    public bool SendEmail { get; set; }

    [StringLength(2048)]
    public string? ActionUrl { get; set; }
}

public sealed record AdminBroadcastResultDto(int RecipientCount, int EmailsSent, int EmailsFailed, int EmailsSkipped);
