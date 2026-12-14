using backend.Data;
using backend.Dtos;
using Microsoft.EntityFrameworkCore;

namespace backend.Services;

public sealed class WorkspaceOwnershipSettings(AppDbContext db, IConfiguration configuration)
{
    public async Task<AdminWorkspaceOwnershipSettingsDto> ReadAsync(CancellationToken cancellationToken)
    {
        var row = await db.OwnershipSettings.AsNoTracking().SingleAsync(setting => setting.Id == 1, cancellationToken);
        return row.Enabled.HasValue
            ? new(row.Enabled.Value, row.InactivityDays, row.RowVersion)
            : new(configuration.GetValue("WorkspaceOwnership:Enabled", false),
                configuration.GetValue("WorkspaceOwnership:InactivityDays", 90), row.RowVersion);
    }

    public async Task<bool> UpdateAsync(
        AdminUpdateWorkspaceOwnershipSettingsDto settings, CancellationToken cancellationToken)
    {
        var updated = await db.OwnershipSettings
            .Where(row => row.Id == 1 && row.RowVersion == settings.RowVersion)
            .ExecuteUpdateAsync(update => update
            .SetProperty(row => row.Enabled, settings.Enabled)
            .SetProperty(row => row.InactivityDays, settings.InactivityDays), cancellationToken);
        return updated == 1;
    }
}
