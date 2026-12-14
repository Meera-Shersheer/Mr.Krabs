using backend.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace backend.Data;

public sealed class HashedRecoveryCodeUserStore(
    AppDbContext context,
    IPasswordHasher<ApplicationUser> passwordHasher,
    IdentityErrorDescriber errors)
    : UserStore<ApplicationUser, IdentityRole, AppDbContext>(context, errors)
{
    // Use the existing Identity token row so pre-existing recovery codes can be migrated in place.
    private const string LoginProvider = "[AspNetUserStore]";
    private const string TokenName = "RecoveryCodes";
    private const string HashFormat = "hashed-v1:";

    public override Task ReplaceCodesAsync(
        ApplicationUser user, IEnumerable<string> recoveryCodes, CancellationToken cancellationToken)
    {
        var hashes = HashCodes(user, recoveryCodes);
        return SetTokenAsync(user, LoginProvider, TokenName, hashes, cancellationToken);
    }

    public override async Task<bool> RedeemCodeAsync(
        ApplicationUser user, string code, CancellationToken cancellationToken)
    {
        var stored = await GetTokenAsync(user, LoginProvider, TokenName, cancellationToken);
        if (string.IsNullOrEmpty(stored))
        {
            return false;
        }

        if (!stored.StartsWith(HashFormat, StringComparison.Ordinal))
        {
            // For a legacy row, Identity calls our ReplaceCodesAsync to hash the remaining codes.
            return await base.RedeemCodeAsync(user, code, cancellationToken);
        }

        var hashes = stored[HashFormat.Length..].Split(';', StringSplitOptions.RemoveEmptyEntries).ToList();
        var match = hashes.FindIndex(hash =>
            passwordHasher.VerifyHashedPassword(user, hash, code) != PasswordVerificationResult.Failed);
        if (match < 0)
        {
            return false;
        }

        hashes.RemoveAt(match);
        // UserManager saves this change with its normal optimistic concurrency check.
        await SetTokenAsync(user, LoginProvider, TokenName, FormatHashes(hashes), cancellationToken);
        return true;
    }

    public async Task HashExistingRecoveryCodesAsync(CancellationToken cancellationToken = default)
    {
        var recoveryTokens = Context.Set<IdentityUserToken<string>>()
            .Where(token => token.LoginProvider == LoginProvider && token.Name == TokenName);

        var legacyCodes = await (
            from token in recoveryTokens
            join user in Context.Users.AsNoTracking() on token.UserId equals user.Id
            where token.Value != null && token.Value != "" && !token.Value.StartsWith(HashFormat)
            select new { User = user, Codes = token.Value }).ToListAsync(cancellationToken);

        foreach (var legacy in legacyCodes)
        {
            var hashes = HashCodes(legacy.User, legacy.Codes.Split(';', StringSplitOptions.RemoveEmptyEntries));
            // A concurrent redemption or regeneration may already have replaced this row.
            await recoveryTokens
                .Where(token => token.UserId == legacy.User.Id && token.Value == legacy.Codes)
                .ExecuteUpdateAsync(update => update.SetProperty(token => token.Value, hashes), cancellationToken);
        }
    }

    private string HashCodes(ApplicationUser user, IEnumerable<string> codes) =>
        FormatHashes(codes.Distinct(StringComparer.Ordinal).Select(code => passwordHasher.HashPassword(user, code)));

    // Keep an empty value for zero codes so Identity's built-in CountCodesAsync still works.
    private static string FormatHashes(IEnumerable<string> hashes)
    {
        var values = string.Join(';', hashes);
        return values.Length == 0 ? values : HashFormat + values;
    }
}
