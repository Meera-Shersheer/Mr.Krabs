namespace backend.Privacy;

internal sealed class ExportDecisionEmail
{
    public long Id { get; set; }
    public Guid RequestId { get; set; }
    public string Decision { get; set; } = null!;
    public int Attempts { get; set; }
    public DateTime NextAttemptAt { get; set; }
    public Guid? Lease { get; set; }
}
