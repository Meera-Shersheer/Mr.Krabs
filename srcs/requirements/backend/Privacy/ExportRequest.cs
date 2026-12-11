namespace backend.Privacy;

internal sealed class ExportRequest
{
    public const string DeletionPurpose = "deletion";
    public const string DeletionFormat = "none";

    public Guid Id { get; set; }
    public string UserId { get; set; } = null!;
    public string Purpose { get; set; } = null!;
    public string Format { get; set; } = null!;
    public int? WorkspaceId { get; set; }
    public DateOnly? StartDate { get; set; }
    public DateOnly? EndDate { get; set; }
    public int? CategoryId { get; set; }
    public string Status { get; set; } = "pending";
    public DateTime SubmittedAt { get; set; }
    public DateTime? DecidedAt { get; set; }
    public DateTime? ExpiresAt { get; set; }
    public DateTime? DownloadedAt { get; set; }
}
