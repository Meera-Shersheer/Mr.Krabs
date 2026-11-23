namespace backend.Models;

public class Notification
{
    public int Id {get; set;}
    public string RecipientUserId  { get; set; } = string.Empty;
    public ApplicationUser RecipientUser { get; set; } = null!;
    public string ActorUserId  { get; set; } = string.Empty;
    public ApplicationUser ActorUser { get; set; } = null!;
    public required string Msg {get; set;}
    public DateTime CreatedAt  {get; set;} = DateTime.UtcNow;
    public bool IsRead {get; set;} = false;
    public byte[] RowVersion { get; set; } = null!;

}
