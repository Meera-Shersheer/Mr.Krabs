using backend.Dtos;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Authorization;
using System.Security.Claims;
using backend.Models;
using backend.Data;

namespace backend.Controllers;

[Authorize]
[Route("api/[controller]")]
[ApiController]
public class TransactionsController : ControllerBase
{
	private readonly AppDbContext _context;
	private readonly UserManager<ApplicationUser> _userManager;

	public TransactionsController(
		AppDbContext context,
		UserManager<ApplicationUser> userManager)
	{
		_context = context;
		_userManager = userManager;
	}

	// Important: [Authorize] ensures the endpoint requires authentication. 
	// The .Where(t => t.UserId == userId) condition ensures the user only retrieves their own transactions. You need both protections.
	[HttpGet]
	public async Task <ActionResult<List <TransactionDto>>> GetAllTransactions()
	{
		// var userId = User.FindFirstValue(
        // ClaimTypes.NameIdentifier);
		// if (userId is null)
		// 	return Unauthorized();

		var transactions = await _context.Transactions //  .Where(t => t.UserId == userId)
			.Select(TransactionRow => new TransactionDto // Select() takes a function describing what to do with each item.
			{
				Id = TransactionRow.Id,
				Name = TransactionRow.Name,
				CategoryId = TransactionRow.CategoryId,
				CategoryName = TransactionRow.Category.Name,
				Amount = TransactionRow.Amount,
				Date = TransactionRow.Date,
				Type = TransactionRow.Type

			}).ToListAsync();
		return Ok(transactions);
	}

	[HttpGet("{id}")]
	public async Task <ActionResult<TransactionDto>> GetTransactionById(int id)
	{
		var TransactionRow = await _context.Transactions
		.Include(t => t.Category)
		.FirstOrDefaultAsync(t => t.Id == id);
		if (TransactionRow is null)
			return NotFound();
		var transaction = new TransactionDto
		{
			Id = TransactionRow.Id,
			Name = TransactionRow.Name,
			CategoryId = TransactionRow.CategoryId,
			CategoryName = TransactionRow.Category.Name,
			Amount = TransactionRow.Amount,
			Date = TransactionRow.Date,
			Type = TransactionRow.Type				
		};
		return Ok(transaction);
	}

	[HttpPost]
	public async Task <ActionResult<TransactionDto>> CreateTransaction(CreateTransactionDto t)
	{
		var currentUser = await _userManager.GetUserAsync(User);
		if (currentUser is null)
			return Unauthorized();
		var CategoryRow = await _context.Categories.FirstOrDefaultAsync(c => c.Name == t.CategoryName);
		if (CategoryRow is null)
		{
			CategoryRow = new Category
			{
				Name = t.CategoryName
			};
			await _context.Categories.AddAsync(CategoryRow);
		}

		var transaction = new Transaction
		{
			Name = t.Name,
			ApplicationUserId = currentUser.Id,
			ApplicationUser = currentUser,
			CategoryId = CategoryRow.Id,
			Category = CategoryRow,
			Amount = t.Amount,
			Date = t.Date,
			Type = t.Type		
		};
		await _context.Transactions.AddAsync(transaction);
		await _context.SaveChangesAsync();
		var transactionDto = new TransactionDto
		{
			Id = transaction.Id,
			Name = transaction.Name,
			CategoryId = transaction.CategoryId,
			CategoryName = transaction.Category.Name,
			Amount = transaction.Amount,
			Date = transaction.Date,
			Type = transaction.Type
		};

		return CreatedAtAction(
			nameof(GetTransactionById),
			new { id = transactionDto.Id},
			transactionDto
		);
	}

	[HttpPut("{id}")]
	public async Task <IActionResult> UpdateTransaction(int id, UpdateTransactionDto d)
	{
		var TransactionRow = await _context.Transactions.FirstOrDefaultAsync(t => t.Id == id);
		if (TransactionRow is null)
			return NotFound();
		var CategoryRow = await _context.Categories.FirstOrDefaultAsync(c => c.Name == d.CategoryName);
		if (CategoryRow is null)
		{
			CategoryRow = new Category
			{
				Name = d.CategoryName
			};
			await _context.Categories.AddAsync(CategoryRow);
		}
		TransactionRow.Name = d.Name;
		TransactionRow.CategoryId = CategoryRow.Id;
		TransactionRow.Category = CategoryRow;
		TransactionRow.Amount = d.Amount; 
		TransactionRow.Date = d.Date;
		TransactionRow.Type = d.Type;
		await _context.SaveChangesAsync();
		return NoContent();
	}

	[HttpDelete("{id}")]
	public async Task <IActionResult> DeleteTransaction(int id)
	{
		var TransactionRow = await _context.Transactions.FirstOrDefaultAsync(t => t.Id == id);
		if (TransactionRow is null)
			return NotFound();
		_context.Transactions.Remove(TransactionRow);
		await _context.SaveChangesAsync();
		return NoContent();	
	}
}



// Does the successful response return data?
// - Yes → usually ActionResult<T>.
// - No → usually IActionResult.


// Does the method perform asynchronous work?
// - Yes → wrap the return type in Task<...>.
// - No → use the regular return type.