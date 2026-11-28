using System.Security.Cryptography;
using System.Text;

namespace backend.Privacy;

public sealed class BackupSourceNamespace
{
    public const string KeyConfiguration = "Privacy:SourceNamespaceKey";
    public const string StoragePrefix = "hmac-v1:";
    private readonly byte[] _key;

    private BackupSourceNamespace(byte[] key) => _key = key;

    public static BackupSourceNamespace? FromConfiguration(string? value)
    {
        if (value is null)
            return null;

        Span<byte> key = stackalloc byte[32];
        return Convert.TryFromBase64String(value, key, out var length) && length == key.Length
            ? new BackupSourceNamespace(key.ToArray())
            : null;
    }

    public string KeyVerifier => Hash("backup-namespace-key-verifier", "");

    public bool MatchesKey(string verifier) => CryptographicOperations.FixedTimeEquals(
        Encoding.ASCII.GetBytes(KeyVerifier), Encoding.ASCII.GetBytes(verifier));

    public static bool IsStoredToken(string value) =>
        value.Length == StoragePrefix.Length + 64 &&
        value.StartsWith(StoragePrefix, StringComparison.Ordinal) &&
        value.AsSpan(StoragePrefix.Length).IndexOfAnyExcept("0123456789ABCDEF") < 0;

    public static bool IsSupportedLegacyNamespace(string value) =>
        value.Length <= 450 && !string.IsNullOrWhiteSpace(value) &&
        !value.StartsWith(StoragePrefix, StringComparison.OrdinalIgnoreCase) &&
        value.AsSpan().IndexOfAnyExceptInRange(' ', '~') < 0;

    // The supported SQL collation ignores ASCII case and trailing spaces for equality.
    public static string Canonicalize(string value) => value.TrimEnd(' ').ToUpperInvariant();

    public string Protect(string value)
    {
        if (!IsSupportedLegacyNamespace(value))
            throw new ArgumentException("Expected a supported legacy backup namespace.", nameof(value));

        return StoragePrefix + Hash("backup-source-namespace", Canonicalize(value));
    }

    private string Hash(string purpose, string value) =>
        Convert.ToHexString(HMACSHA256.HashData(_key, Encoding.UTF8.GetBytes(purpose + "\0" + value)));
}
