namespace backend.Models;

public class ImportedRecordMapping
{
    public int Id { get; set; }

    public string UserId { get; set; } = string.Empty;

    public string SourceNamespace { get; set; } = string.Empty;

    public string EntityType { get; set; } = string.Empty;

    public int SourceRecordId { get; set; }

    public int DestinationRecordId { get; set; }

    public string ContentHash { get; set; } = string.Empty;
}