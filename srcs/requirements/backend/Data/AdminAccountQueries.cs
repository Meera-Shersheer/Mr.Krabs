namespace backend.Data;

internal static class AdminAccountQueries
{
    // Administrative lockouts last until reactivation, which is available only for suspensions.
    internal const string ModerationProvider = "AdminModeration";
    internal const string BanReasonToken = "BanReason";

    internal static readonly DateTimeOffset AdministrativeLockoutEnd = DateTimeOffset.MaxValue;

    internal static IQueryable<string> SelectAdminUserIds(AppDbContext context) =>
        context.UserRoles
            .Where(userRole => context.Roles.Any(role => role.Id == userRole.RoleId && role.NormalizedName == "ADMIN"))
            .Select(userRole => userRole.UserId);

    internal static IQueryable<string> SelectActiveAdminUserIds(AppDbContext context)
    {
        var adminUserIds = SelectAdminUserIds(context);
        return context.Users
            .Where(user => user.LockoutEnd != AdministrativeLockoutEnd && adminUserIds.Contains(user.Id))
            .Select(user => user.Id);
    }
}
