// using Microsoft.AspNetCore.Mvc;
// using Microsoft.EntityFrameworkCore;
// using Microsoft.AspNetCore.Identity;
// using Microsoft.AspNetCore.Authorization;
// using backend.Models;
// using backend.Data;
// using backend.Dtos;

// namespace backend.Controllers;

// [Authorize] 
// [Route("api/[controller]")]
// [ApiController]
// public class CategoriesController : ControllerBase
// {
// 	private readonly AppDbContext _context;
// 	private readonly UserManager<ApplicationUser> _userManager;
// 	public CategoriesController(AppDbContext context, UserManager<ApplicationUser> userManager)
// 	{
// 		_context = context;
// 		_userManager = userManager;
// 	}

// 	// GET /api/categories
// 	[HttpGet]
// 	public async Task <ActionResult<List <CategoryDto>>> GetAllCategories()
//     {
        
//     }

//     // GET /api/categories/{id}
//     [HttpGet("{id}")]
// 	public async Task <ActionResult<CategoryDto>> GetCategoryById(int id)
//     {
        
//     }

// 	// POST /api/categories
// 	[HttpPost]
// 	public async Task <ActionResult<SavingGoalDto>> CreateCategory(CreateCategoryDto c)
//     {
        
//     }   

// 	// PUT /api/categories/{id}
// 	[HttpPut("{id}")]
// 	public async Task <IActionResult> UpdateCategory(int id, UpdateCategoryDto c)
//     {
        
//     }

// 	// DELETE /api/categories/{id}
// 	[HttpDelete("{id}")]
// 	public async Task <IActionResult> DeleteCategory(int id)
//     {
        
//     }    

// }
