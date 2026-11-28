namespace backend.Privacy;

internal static class BackupLimits
{
    public const long MaxRequestBytes = 4 * 1024 * 1024;
    public const int MaxRecords = 10_000;
}
