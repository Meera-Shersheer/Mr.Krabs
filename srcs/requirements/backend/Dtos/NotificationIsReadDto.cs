
using System.ComponentModel.DataAnnotations;

namespace backend.Dtos;

public class NotificationIsReadDto
{
    [Required]
    public bool IsRead {get; set;}
    
    [Required]
    public required byte[] RowVersion { get; set; }

}
