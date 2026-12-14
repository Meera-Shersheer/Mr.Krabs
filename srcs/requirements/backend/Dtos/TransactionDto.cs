using backend.Models;

namespace backend.Dtos;

// Response DTO: backend sends this to the frontend.
public class TransactionDto
{
    public int Id { get; set; }
    public required string Name { get; set; }
    public decimal Amount { get; set; }
    public DateOnly Date { get; set; }
    public TransactionType Type { get; set; }
    public int WorkspaceId { get; set; }
    public int CategoryId { get; set; }
    public required string CategoryName { get; set; }
    public required string? CreatedByUserId { get; set; }
    public required byte[] RowVersion { get; set; }

}