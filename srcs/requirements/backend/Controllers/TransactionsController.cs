// using backend.Dtos;
// using Microsoft.AspNetCore.Mvc;
// using Microsoft.EntityFrameworkCore;
// using Microsoft.AspNetCore.Identity;
// using Microsoft.AspNetCore.Authorization;
// using backend.Models;
// using backend.Data;

// namespace backend.Controllers;

// // public ClaimsPrincipal User { get; } is defined in ControllerBase
// // The type, ClaimsPrincipal, represents the identity and claims associated with the current HTTP request.
// // ControllerBase.User refers to HttpContext.User


// [Authorize] // ensures the endpoint requires authentication, so if User is not authenticated the response is 401 Unauthorized
// [Route("api/[controller]")]
// [ApiController]
// public class TransactionsController : ControllerBase
// {
// 	private readonly AppDbContext _context;
// 	private readonly UserManager<ApplicationUser> _userManager;

// 	// AppDbContext gives you access to database entities, 
// 	// while UserManager<ApplicationUser> provides Identity-specific operations for managing users.
// 	public TransactionsController(AppDbContext context, UserManager<ApplicationUser> userManager)
// 	{
// 		_context = context;
// 		_userManager = userManager;
// 	}

// 	[HttpGet]
// 	// async : lets the method use await
// 	// Task<ActionResult<List<TransactionDto>>> : the asynchronous operation that will eventually produce that action result.
// 	public async Task <ActionResult<List <TransactionDto>>> GetAllTransactions()
// 	{
// 		// GetUserAsync() uses the authenticated user's identity to retrieve the corresponding ApplicationUser entity
// 		var currentUser = await _userManager.GetUserAsync(User);
// 		if (currentUser is null)
// 			return Unauthorized();
// 		var transactions = await _context.Transactions 
// 			.Where(TransactionRow => TransactionRow.ApplicationUserId == currentUser.Id)
// 			.Select(TransactionRow => new TransactionDto // Select() takes a function describing what to do with each item.
// 			{
// 				Id = TransactionRow.Id,
// 				Name = TransactionRow.Name,
// 				CategoryId = TransactionRow.CategoryId,
// 				CategoryName = TransactionRow.Category.Name,
// 				Amount = TransactionRow.Amount,
// 				Date = TransactionRow.Date,
// 				Type = TransactionRow.Type

// 			}).ToListAsync();
// 		// ok method creates and returns OkObjectResult containing transactions
// 		return Ok(transactions);
// 		// ASP.NET Core then processes that result and serializes the data into JSON
// 	}

// 	[HttpGet("{id}")]
// 	public async Task <ActionResult<TransactionDto>> GetTransactionById(int id)
// 	{
// 		// GetUserAsync() uses the authenticated user's identity to retrieve the corresponding ApplicationUser entity
// 		var currentUser = await _userManager.GetUserAsync(User);
// 		if (currentUser is null)
// 			return Unauthorized();
// 		var TransactionRow = await _context.Transactions
// 		.Include(t => t.Category) // Include tells EF Core to load the related category entity along with the transaction.
// 		.FirstOrDefaultAsync(t => t.ApplicationUserId == currentUser.Id && t.Id == id);
// 		if (TransactionRow is null)
// 			return NotFound();
// 		var transaction = new TransactionDto
// 		{
// 			Id = TransactionRow.Id,
// 			Name = TransactionRow.Name,
// 			CategoryId = TransactionRow.CategoryId,
// 			CategoryName = TransactionRow.Category.Name,
// 			Amount = TransactionRow.Amount,
// 			Date = TransactionRow.Date,
// 			Type = TransactionRow.Type
// 		};
// 		return Ok(transaction);
// 	}

// 	[HttpPost]
// 	public async Task <ActionResult<TransactionDto>> CreateTransaction(CreateTransactionDto t)
// 	{
// 		// GetUserAsync() uses the authenticated user's identity to retrieve the corresponding ApplicationUser entity
// 		var currentUser = await _userManager.GetUserAsync(User);
// 		if (currentUser is null)
// 			return Unauthorized();
// 		var CategoryRow = await _context.Categories.FirstOrDefaultAsync(c => c.ApplicationUserId == currentUser.Id && c.Name == t.CategoryName);
// 		if (CategoryRow is null)
// 		{
// 			CategoryRow = new Category
// 			{
// 				Name = t.CategoryName,
// 				ApplicationUserId = currentUser.Id,
// 				ApplicationUser = currentUser				
// 			};
// 			await _context.Categories.AddAsync(CategoryRow);
// 		}

// 		var transaction = new Transaction
// 		{
// 			Name = t.Name,
// 			ApplicationUserId = currentUser.Id,
// 			ApplicationUser = currentUser,
// 			CategoryId = CategoryRow.Id,
// 			Category = CategoryRow,
// 			Amount = t.Amount,
// 			Date = t.Date,
// 			Type = t.Type
// 		};
// 		await _context.Transactions.AddAsync(transaction);
// 		await _context.SaveChangesAsync();
// 		var transactionDto = new TransactionDto
// 		{
// 			Id = transaction.Id,
// 			Name = transaction.Name,
// 			CategoryId = transaction.CategoryId,
// 			CategoryName = transaction.Category.Name,
// 			Amount = transaction.Amount,
// 			Date = transaction.Date,
// 			Type = transaction.Type
// 		};

// 		return CreatedAtAction(
// 			nameof(GetTransactionById),
// 			new { id = transactionDto.Id},
// 			transactionDto
// 		);
// 	}

// 	[HttpPut("{id}")]
// 	public async Task <IActionResult> UpdateTransaction(int id, UpdateTransactionDto d)
// 	{
// 		// GetUserAsync() uses the authenticated user's identity to retrieve the corresponding ApplicationUser entity
// 		var currentUser = await _userManager.GetUserAsync(User);
// 		if (currentUser is null)
// 			return Unauthorized();		
// 		var TransactionRow = await _context.Transactions.FirstOrDefaultAsync(t => t.ApplicationUserId == currentUser.Id && t.Id == id);
// 		if (TransactionRow is null)
// 			return NotFound();
// 		var CategoryRow = await _context.Categories.FirstOrDefaultAsync(c => c.ApplicationUserId == currentUser.Id && c.Name == d.CategoryName);
// 		if (CategoryRow is null)
// 		{
// 			CategoryRow = new Category
// 			{
// 				Name = d.CategoryName,
// 				ApplicationUserId = currentUser.Id,
// 				ApplicationUser = currentUser
// 			};
// 			await _context.Categories.AddAsync(CategoryRow);
// 		}
// 		TransactionRow.Name = d.Name;
// 		TransactionRow.CategoryId = CategoryRow.Id;
// 		TransactionRow.Category = CategoryRow;
// 		TransactionRow.Amount = d.Amount;
// 		TransactionRow.Date = d.Date;
// 		TransactionRow.Type = d.Type;
// 		await _context.SaveChangesAsync();
// 		return NoContent();
// 	}

// 	[HttpDelete("{id}")]
// 	public async Task <IActionResult> DeleteTransaction(int id)
// 	{
// 		// GetUserAsync() uses the authenticated user's identity to retrieve the corresponding ApplicationUser entity
// 		var currentUser = await _userManager.GetUserAsync(User);
// 		if (currentUser is null)
// 			return Unauthorized();		
// 		var TransactionRow = await _context.Transactions.FirstOrDefaultAsync(t => t.ApplicationUserId == currentUser.Id && t.Id == id);
// 		if (TransactionRow is null)
// 			return NotFound();
// 		_context.Transactions.Remove(TransactionRow);
// 		await _context.SaveChangesAsync();
// 		return NoContent();
// 	}
// }



// // Does the successful response return data?
// // - Yes → usually ActionResult<T>.
// // - No → usually IActionResult.


// // Does the method perform asynchronous work?
// // - Yes → wrap the return type in Task<...>.
// // - No → use the regular return type.

// // Situation												Typical response
// // No authentication credentials provided					401 Unauthorized
// // Invalid or expired bearer token							401 Unauthorized
// // Authenticated, but lacking required permission or role	403 Forbidden
// // Authenticated and authorized								The endpoint executes

// // Where()					Builds a filtered query
// // Select()					Builds a projected query
// // OrderBy()				Builds a sorted query
// // FirstOrDefaultAsync()	Executes the query and retrieves one result
// // ToListAsync()			Executes the query and retrieves a list