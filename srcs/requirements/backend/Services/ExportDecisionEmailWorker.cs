using backend.Data;
using backend.Privacy;
using Microsoft.EntityFrameworkCore;

namespace backend.Services;

internal sealed class ExportDecisionEmailWorker(IServiceScopeFactory scopes,
    ILogger<ExportDecisionEmailWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                if (await DeliverNextAsync(stoppingToken))
                    continue;
            }
            catch (Exception) when (!stoppingToken.IsCancellationRequested)
            {
                logger.LogWarning("The export email queue is temporarily unavailable.");
                await Task.Delay(TimeSpan.FromSeconds(30), stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                return;
            }

            await Task.Delay(TimeSpan.FromSeconds(2), stoppingToken);
        }
    }

    private async Task<bool> DeliverNextAsync(CancellationToken cancellationToken)
    {
        await using var scope = scopes.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var now = DateTime.UtcNow;
        // Deliver earlier decisions of the same request before later ones.
        var eligible = context.ExportDecisionEmails.Where(row => row.NextAttemptAt <= now &&
            !context.ExportDecisionEmails.Any(previous => previous.RequestId == row.RequestId && previous.Id < row.Id));
        var pending = await eligible.AsNoTracking().OrderBy(row => row.NextAttemptAt).ThenBy(row => row.Id)
            .FirstOrDefaultAsync(cancellationToken);
        if (pending is null)
            return false;

        // Claim the job so another API instance does not send it at the same time.
        var lease = Guid.NewGuid();
        var claimed = await eligible.Where(row => row.Id == pending.Id).ExecuteUpdateAsync(update => update
            .SetProperty(row => row.Lease, lease)
            .SetProperty(row => row.NextAttemptAt, now.AddMinutes(2)), cancellationToken);
        if (claimed == 0)
            return true;

        var recipient = await (from request in context.ExportRequests
                               join user in context.Users on request.UserId equals user.Id
                               where request.Id == pending.RequestId
                               select new { user.Email, request.Purpose }).SingleOrDefaultAsync(cancellationToken);
        var owned = context.ExportDecisionEmails.Where(row => row.Id == pending.Id && row.Lease == lease);
        if (recipient is null || string.IsNullOrWhiteSpace(recipient.Email))
        {
            await owned.ExecuteDeleteAsync(cancellationToken);
            return true;
        }

        var sender = scope.ServiceProvider.GetRequiredService<IEmailSender>();
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(30));
        // Send the confirmation to the requester's current email address.
        var sent = await PrivacyEmail.TrySendAsync(sender, logger, recipient.Email, "Your export request",
            $"Your {recipient.Purpose} export request was {pending.Decision}. Sign in to see its status.", timeout.Token);
        if (sent)
        {
            await owned.ExecuteDeleteAsync(cancellationToken);
        }
        else
        {
            // Keep the job and wait longer before trying again.
            var attempts = Math.Min(pending.Attempts + 1, 11);
            var backoff = TimeSpan.FromSeconds(Math.Min(3600, 5 * (1 << (attempts - 1))));
            await owned.ExecuteUpdateAsync(update => update
                .SetProperty(row => row.Lease, (Guid?)null)
                .SetProperty(row => row.Attempts, attempts)
                .SetProperty(row => row.NextAttemptAt, DateTime.UtcNow.Add(backoff)), cancellationToken);
        }
        return true;
    }
}
