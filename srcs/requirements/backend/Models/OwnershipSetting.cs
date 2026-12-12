namespace backend.Models;

public sealed class OwnershipSetting
{
    public int Id { get; set; }
    public bool? Enabled { get; set; }
    public int InactivityDays { get; set; }
}
