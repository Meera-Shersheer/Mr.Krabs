using System.Data;
using backend.Data;
using Microsoft.EntityFrameworkCore;

namespace backend.Privacy;

internal static class BackupNamespaceBackfill
{
    public static async Task<int> RunAsync(AppDbContext context, IConfiguration configuration, bool apply)
    {
        var protection = BackupSourceNamespace.FromConfiguration(configuration[BackupSourceNamespace.KeyConfiguration]);
        if (protection is null)
            return Stop("Configure the persistent 32-byte Base64 namespace key.");

        var migrations = await context.Database.GetAppliedMigrationsAsync();
        if (!migrations.Any(migration => migration.EndsWith("_AddBackupNamespaceState", StringComparison.Ordinal)))
            return Stop("Apply the AddBackupNamespaceState migration first.");

        await using var transaction = await context.Database.BeginTransactionAsync(IsolationLevel.Serializable);
        var state = await context.BackupNamespaceStates.SingleOrDefaultAsync();
        var mappings = await context.ImportedRecordMappings.ToListAsync();

        if (state is not null)
        {
            if (state.Id != BackupNamespaceState.SingletonId || !protection.MatchesKey(state.KeyVerifier))
                return Stop("The namespace key does not match this database.");
            if (mappings.Any(mapping => !BackupSourceNamespace.IsStoredToken(mapping.SourceNamespace)))
                return Stop("Unexpected namespace format in a converted database.");

            Console.WriteLine($"Already converted. Verified {mappings.Count} mapping rows.");
            return 0;
        }

        var unsupported = mappings.Count(mapping =>
            !BackupSourceNamespace.IsSupportedLegacyNamespace(mapping.SourceNamespace));
        if (unsupported > 0)
            return Stop($"Unsupported or already protected namespaces: {unsupported}.");

        var groups = mappings.GroupBy(mapping => BackupSourceNamespace.Canonicalize(mapping.SourceNamespace))
            .ToList();
        var tokens = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var group in groups)
        {
            var canonical = group.Key;
            var alternate = canonical.ToLowerInvariant() + " ";
            var expectedIds = group.Select(mapping => mapping.Id).ToHashSet();

            // Use the column's SQL equality to verify each proposed group against the existing rows.
            var databaseIds = await context.ImportedRecordMappings
                .Where(mapping => mapping.SourceNamespace == canonical)
                .Select(mapping => mapping.Id).ToListAsync();
            var alternateIds = await context.ImportedRecordMappings
                .Where(mapping => mapping.SourceNamespace == alternate)
                .Select(mapping => mapping.Id).ToListAsync();
            if (!expectedIds.SetEquals(databaseIds) || !expectedIds.SetEquals(alternateIds))
                return Stop("The proposed canonicalization disagrees with database namespace equality.");

            var token = protection.Protect(group.First().SourceNamespace);
            if (!tokens.TryAdd(token, canonical))
                return Stop("Two distinct namespace groups would produce the same stored token.");
        }

        // SQL equality has already been checked. Each existing unique-index group keeps its members.
        Console.WriteLine($"Legacy mappings: {mappings.Count}. SQL namespace groups: {groups.Count}. Projected unique-index collisions: 0.");
        if (!apply)
            return 0;

        foreach (var group in groups)
        {
            var token = protection.Protect(group.First().SourceNamespace);
            foreach (var mapping in group)
                mapping.SourceNamespace = token;
        }

        context.BackupNamespaceStates.Add(new BackupNamespaceState
        {
            Id = BackupNamespaceState.SingletonId,
            KeyVerifier = protection.KeyVerifier
        });
        await context.SaveChangesAsync();
        await transaction.CommitAsync();
        Console.WriteLine($"Converted {mappings.Count} mapping rows in one transaction.");
        return 0;
    }

    private static int Stop(string reason)
    {
        Console.Error.WriteLine($"{reason} No mapping rows changed.");
        return 2;
    }
}
