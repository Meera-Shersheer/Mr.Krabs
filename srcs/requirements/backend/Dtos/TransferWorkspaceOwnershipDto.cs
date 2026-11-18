
namespace backend.Dtos;

// We need to make sure neither the current owner nor the target member 
// has changed since the client retrieved their information.
public class TransferWorkspaceOwnershipDto
{
    public required byte[] CurrentOwnerRowVersion { get; set; }
    public required byte[] NewOwnerRowVersion { get; set; }
}