namespace backend.Dtos;

public class NotificationDto
{
    public int Id {get; set;}
    public required string RecipientUserId  { get; set; }
    public required string? ActorUserId  { get; set; }
    public required string ActorUserFullName  { get; set; }
    public required string Msg {get; set;}
    public DateTime CreatedAt  {get; set;}
    public bool IsRead {get; set;}
    public required byte[] RowVersion { get; set; }

}
