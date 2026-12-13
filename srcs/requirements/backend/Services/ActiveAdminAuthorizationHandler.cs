using backend.Data;
using backend.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace backend.Services;

public sealed class ActiveAdminRequirement : IAuthorizationRequirement
{
    public const string PolicyName = "ActiveAdmin";
}

public sealed class ActiveAdminAuthorizationHandler : AuthorizationHandler<ActiveAdminRequirement>
{
    private readonly AppDbContext _context;
    private readonly UserManager<ApplicationUser> _userManager;

    public ActiveAdminAuthorizationHandler(AppDbContext context, UserManager<ApplicationUser> userManager)
    {
        _context = context;
        _userManager = userManager;
    }

    protected override async Task HandleRequirementAsync(
        AuthorizationHandlerContext context, ActiveAdminRequirement requirement)
    {
        if (context.User.Identity?.IsAuthenticated != true)
            return;

        var userId = _userManager.GetUserId(context.User);
        if (userId is null)
            return;

        var cancellationToken = context.Resource is HttpContext request
            ? request.RequestAborted
            : CancellationToken.None;

        if (await AdminAccountQueries.SelectActiveAdminUserIds(_context)
            .AnyAsync(id => id == userId, cancellationToken))
            context.Succeed(requirement);
    }
}
