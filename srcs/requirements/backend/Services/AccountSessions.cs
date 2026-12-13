using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using backend.Data;
using backend.Models;
using Microsoft.EntityFrameworkCore;

namespace backend.Services;

internal static class AccountSessions
{
    internal const string StampClaim = "session_stamp";

    internal static string HashStamp(string? stamp) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(stamp ?? "")));

    internal static void Revoke(ApplicationUser user)
    {
        user.SecurityStamp = Guid.NewGuid().ToString("N");
        user.RefreshToken = null;
        user.RefreshTokenExpiryTime = DateTime.UtcNow;
    }

    internal static async Task<bool> IsCurrentAsync(
        ClaimsPrincipal? principal, AppDbContext db, CancellationToken cancellationToken)
    {
        var userId = principal?.FindFirstValue(ClaimTypes.NameIdentifier);
        var stamp = principal?.FindFirstValue(StampClaim);
        if (userId is null || stamp is null || principal?.FindFirstValue("two_factor") != "true")
            return false;

        var account = await db.Users.AsNoTracking()
            .Where(user => user.Id == userId && user.EmailConfirmed && user.TwoFactorEnabled &&
                user.LockoutEnd != AdminAccountQueries.AdministrativeLockoutEnd)
            .Select(user => new { user.SecurityStamp })
            .SingleOrDefaultAsync(cancellationToken);

        return account is not null && string.Equals(HashStamp(account.SecurityStamp), stamp, StringComparison.Ordinal);
    }
}
