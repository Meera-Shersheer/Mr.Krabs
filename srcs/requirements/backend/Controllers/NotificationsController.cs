using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Authorization;
using backend.Models;
using backend.Data;
using backend.Dtos;
using backend.Services;

namespace backend.Controllers;

[Authorize]
[Route("api/[controller]")]
[ApiController]
public class NotificationsController : ControllerBase
{
    private readonly AppDbContext _context;
    private readonly UserManager<ApplicationUser> _userManager; 

	public NotificationsController(AppDbContext context, UserManager<ApplicationUser> userManager)
	{
		_context = context;
		_userManager = userManager;
	}  

    // GET /api/notifications
	[HttpGet]
	public async Task<IActionResult> GetAllNotifications([FromQuery] int page = 1, [FromQuery] int pageSize = 25)
    {
		if (!SearchValidation.IsValidPage(page, pageSize))
			return BadRequest("Invalid page or page size.");

		var currentUser = await _userManager.GetUserAsync(User);
		if (currentUser is null)
			return Unauthorized();

		var notifications = _context.Notifications
			.AsNoTracking()
            .Where(n => n.RecipientUserId == currentUser.Id)
            .OrderByDescending(n => n.CreatedAt);

		var total = await notifications.CountAsync();
		var unreadCount = await notifications.CountAsync(n => !n.IsRead);
		var items = await notifications
			.Skip((page - 1) * pageSize)
			.Take(pageSize)
			.Select(n => new NotificationDto
            {
                Id = n.Id,
                RecipientUserId = n.RecipientUserId,
                ActorUserId = n.ActorUserId,
                ActorUserFullName = n.ActorUserId == null
                    ? AccountDeletionService.GetUnattributedNotificationActorName(n.Msg)
                    : n.ActorUser == null ? string.Empty : n.ActorUser.FullName,
                Msg = n.Msg,
                CreatedAt = n.CreatedAt,
                IsRead = n.IsRead,
                RowVersion = n.RowVersion
            })
            .ToListAsync();

		return Ok(new
		{
			page,
			pageSize,
			total,
			totalPages = SearchValidation.TotalPages(total, pageSize),
			unreadCount,
			items
		});
    }

	[HttpPatch("read-all")]
	public async Task<IActionResult> MarkAllNotificationsRead()
	{
		var currentUser = await _userManager.GetUserAsync(User);
		if (currentUser is null)
			return Unauthorized();

		await _context.Notifications
			.Where(n => n.RecipientUserId == currentUser.Id && !n.IsRead)
			.ExecuteUpdateAsync(s => s.SetProperty(n => n.IsRead, true));

		return NoContent();
	}

	[HttpDelete("all")]
	public async Task<IActionResult> DeleteAllNotifications()
	{
		var currentUser = await _userManager.GetUserAsync(User);
		if (currentUser is null)
			return Unauthorized();

		await _context.Notifications
			.Where(n => n.RecipientUserId == currentUser.Id)
			.ExecuteDeleteAsync();

		return NoContent();
	}

    // GET /api/notifications/{id}
	[HttpGet("{id}")]
	public async Task <ActionResult<NotificationDto>> GetNotificationById(int id)
    {
		var currentUser = await _userManager.GetUserAsync(User);
		if (currentUser is null)
			return Unauthorized();
        var notification = await _context.Notifications
            .Where(n => n.Id == id)
            .Select(n => new NotificationDto
            {
                Id = n.Id,
                RecipientUserId = n.RecipientUserId,
                ActorUserId = n.ActorUserId,
                ActorUserFullName = n.ActorUserId == null
                    ? AccountDeletionService.GetUnattributedNotificationActorName(n.Msg)
                    : n.ActorUser == null ? string.Empty : n.ActorUser.FullName,
                Msg = n.Msg,
                CreatedAt = n.CreatedAt,
                IsRead = n.IsRead,
                RowVersion = n.RowVersion
            })
            .FirstOrDefaultAsync();
        if (notification is null)
            return NotFound("notification not found");
        if (notification.RecipientUserId != currentUser.Id)
            return Forbid();    
        return Ok(notification);            
    }

    // PATCH	/api/notifications/{id}/read
    [HttpPatch("{id}/read")]
	public async Task <IActionResult> UpdateNotificationReadStatus(int id, NotificationIsReadDto dto)
    {
		var currentUser = await _userManager.GetUserAsync(User);
		if (currentUser is null)
			return Unauthorized();
        var notification = await _context.Notifications
            .FirstOrDefaultAsync(n => n.Id == id);            
        if (notification is null)
            return NotFound("notification not found");
        if (notification.RecipientUserId != currentUser.Id)
            return Forbid();
        if (dto.RowVersion is null || dto.RowVersion.Length != 8)
            return BadRequest("A valid RowVersion is required.");            
        _context.Entry(notification)
            .Property(n => n.RowVersion)
            .OriginalValue = dto.RowVersion;                 
        notification.IsRead = dto.IsRead;
        try
        {
            await _context.SaveChangesAsync();
        }
        catch (DbUpdateConcurrencyException)
        {
            return Conflict("Notification was modified or deleted by another request.");
        }
        return NoContent();                       
    }


    // DELETE	/api/notifications/{id}
    [HttpDelete("{id}")]
	public async Task <IActionResult> DeleteNotification(int id, [FromQuery] byte[]? rowVersion)
    {
		var currentUser = await _userManager.GetUserAsync(User);
		if (currentUser is null)
			return Unauthorized();
        var notification = await _context.Notifications
            .FirstOrDefaultAsync(n => n.Id == id);            
        if (notification is null)
            return NotFound("notification not found");
        if (notification.RecipientUserId != currentUser.Id)
            return Forbid();
        if (rowVersion is null || rowVersion.Length != 8)
            return BadRequest("A valid RowVersion is required.");    
        _context.Entry(notification)
            .Property(n => n.RowVersion)
            .OriginalValue = rowVersion;               
        _context.Remove(notification); 
        try
        {
            await _context.SaveChangesAsync();
        }
        catch (DbUpdateConcurrencyException)
        {
            return Conflict("Notification was modified or deleted by another request.");
        }
        return NoContent();               
    }

}
