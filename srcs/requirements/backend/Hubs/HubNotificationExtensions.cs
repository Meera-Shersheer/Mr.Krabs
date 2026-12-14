using backend.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.SignalR;

namespace backend.Hubs;

public static class HubNotificationExtensions
{
    public static async Task SendAdminDashboardChangedToAdminsAsync(
        this IHubContext<FinancialTrackerHub> hubContext,
        AppDbContext context,
        CancellationToken cancellationToken = default)
    {
        var adminIds = await AdminAccountQueries
            .SelectActiveAdminUserIds(context)
            .ToListAsync(cancellationToken);

        if (adminIds.Count > 0)
        {
            await hubContext.Clients.Users(adminIds)
                .SendAsync("AdminDashboardChanged", cancellationToken: cancellationToken);
        }
    }

    public static Task SendNotificationsUpdatedToUsersAsync(
        this IHubContext<FinancialTrackerHub> hubContext,
        IEnumerable<string> userIds)
    {
        var sends = userIds
            .Distinct(StringComparer.Ordinal)
            .Select(userId =>
                hubContext.Clients.User(userId).SendAsync("NotificationsUpdated"));

        return Task.WhenAll(sends);
    }
}
