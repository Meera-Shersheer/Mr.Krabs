namespace backend.Privacy;

internal sealed class BackupNamespaceState
{
    public const int SingletonId = 1;

    public int Id { get; set; }
    public string KeyVerifier { get; set; } = string.Empty;
}
