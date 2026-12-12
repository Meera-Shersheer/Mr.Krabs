using backend.Dtos;

namespace backend.Services;

public sealed class WorkspaceOwnershipSettings(IConfiguration configuration)
{
    private AdminWorkspaceOwnershipSettingsDto? _override;

    public AdminWorkspaceOwnershipSettingsDto Current => Volatile.Read(ref _override) ??
        new AdminWorkspaceOwnershipSettingsDto(
            configuration.GetValue("WorkspaceOwnership:Enabled", false),
            configuration.GetValue("WorkspaceOwnership:InactivityDays", 90));

    public void Update(AdminWorkspaceOwnershipSettingsDto settings) => Volatile.Write(ref _override, settings);
}
