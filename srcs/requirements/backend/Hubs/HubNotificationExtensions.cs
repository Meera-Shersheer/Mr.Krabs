using Microsoft.AspNetCore.SignalR;

namespace backend.Hubs;

public static class HubNotificationExtensions
{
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
