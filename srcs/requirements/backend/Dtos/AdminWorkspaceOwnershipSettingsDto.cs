namespace backend.Dtos;

public sealed record AdminWorkspaceOwnershipSettingsDto(bool Enabled, int InactivityDays, byte[] RowVersion);
