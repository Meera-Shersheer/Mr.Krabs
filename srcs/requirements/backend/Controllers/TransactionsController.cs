using backend.Dtos;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using backend.Models;


namespace backend.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    public class TransactionsController : ControllerBase
    {
		private readonly AppDbContext _context;

		public TransactionsController(AppDbContext context) // provided through DI
		{
			_context = context;
		}
		[HttpGet]
		public async Task <ActionResult<List <TransactionDto>>> GetAll()
		{
			var transactions = await _context.Transactions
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
		public async Task <ActionResult<TransactionDto>> GetById(int id)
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
    }
}


// Does the successful response return data?
// - Yes → usually ActionResult<T>.
// - No → usually IActionResult.


// Does the method perform asynchronous work?
// - Yes → wrap the return type in Task<...>.
// - No → use the regular return type.