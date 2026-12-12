using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;
using backend.Data;
using backend.Models;
using backend.Services;

namespace backend.Hubs;

[Authorize] // access to this hub requires an authenticated user
public class FinancialTrackerHub : Hub
{
    private readonly AppDbContext _context;
    private readonly ConnectionTracker _tracker;


    public FinancialTrackerHub(AppDbContext context, ConnectionTracker tracker)
    {
        _context = context;
        _tracker = tracker;
    }
    

    // SignalR automatically calls it whenever a client establishes a connection to your Hub, You don't call it yourself
    // User opens your Financial Tracker, React establishes a SignalR connection, 
    // SignalR connects the client to your Hub, OnConnectedAsync() executes.
    // What happens when a client connects
    public override async Task OnConnectedAsync()
    {
        var userId = Context.UserIdentifier;
        if (userId is null)
        {
            Context.Abort();
            return;
        }

        _tracker.AddConnection(userId, Context.ConnectionId, Context.Abort);
        // Register first so a concurrent suspension can find and abort this connection.
        if (!await AccountSessions.IsCurrentAsync(Context.User, _context, Context.ConnectionAborted))
        {
            Context.Abort();
            return;
        }

        await base.OnConnectedAsync();
    }

    // SignalR invokes this automatically when a connection ends:
    // The user closes the browser, The internet connection is lost, 
    // The frontend stops the connection, The server terminates the connection.
    // SignalR automatically removes disconnected connections from their groups
    public override async Task OnDisconnectedAsync(Exception? exception)
    {
        var userId = Context.UserIdentifier;
        if (userId is not null)
            _tracker.RemoveConnection(userId, Context.ConnectionId);        
        await base.OnDisconnectedAsync(exception);
    }
    
    // the frontend calls the method like this await connection.invoke("JoinWorkspaceGroup", 5);
    // thrown exception are caught by the frontend
    public async Task JoinWorkspaceGroup(int workspaceId)
    {
        var userId = Context.UserIdentifier;
        if (userId is null)
            throw new HubException("User is not authenticated.");
        var isMember = await _context.WorkspaceMembers
            .AnyAsync(wm =>
                wm.WorkspaceId == workspaceId &&
                wm.UserId == userId,
                Context.ConnectionAborted); // Detects cancellation of the connection to stop the operation
        if (!isMember)
            throw new HubException("You are not a member of this workspace.");
        await Groups.AddToGroupAsync(Context.ConnectionId, $"workspace_{workspaceId}", Context.ConnectionAborted);
        // Check membership again to handle the race condition case where the user was removed 
        // from the workspace between the initial check and adding to the group
        isMember = await _context.WorkspaceMembers
            .AnyAsync(wm =>
                wm.WorkspaceId == workspaceId &&
                wm.UserId == userId,
                Context.ConnectionAborted);
        if (!isMember)
        {
            await Groups.RemoveFromGroupAsync(
                Context.ConnectionId,
                $"workspace_{workspaceId}",
                Context.ConnectionAborted);
            throw new HubException("You are no longer a member of this workspace.");
        }                
    }

    public async Task LeaveWorkspaceGroup(int workspaceId)
    {
        var userId = Context.UserIdentifier;
        if (userId is null)
            throw new HubException("User is not authenticated.");
        await Groups.RemoveFromGroupAsync(Context.ConnectionId, $"workspace_{workspaceId}", Context.ConnectionAborted);        
    }    
}





// why inherit from Hub?
// Because SignalR provides functionality that you would otherwise have to implement yourself.
// For example, the Hub class gives you access to:

// Property	      What it gives you
// Clients	      Access to connected clients so you can send them messages.
// Context	      Information about the current connection and user.
// Groups	      Functionality to add/remove connections from groups.

// Think of Hub as a communication endpoint that supports two-way communication.
// - Frontend → Backend: The frontend can invoke methods on your hub.
// - Backend → Frontend: Your backend can send messages to connected clients.
// Unlike ordinary REST API requests, SignalR allows an ongoing connection through which messages can travel in both directions.

// Controller action → Invoked through an HTTP request.
// Hub method → Invoked through a SignalR connection.

// Who establishes the SignalR connection?
// The frontend establishes it. SignalR's JavaScript client initiates the connection to your ASP.NET Core backend.
// Your backend exposes the hub endpoint, but it doesn't independently create connections for users.

// Context.ConnectionAborted: Its type is CancellationToken.
// Think of a CancellationToken as a signal that tells an operation:
// The thing that requested this operation is no longer interested in waiting for it. 
// You can stop working if possible.


// 	            FinancialTrackerHub                             IHubContext<FinancialTrackerHub>
// Purpose	    Handle client-to-server Hub calls	            Send messages from outside the Hub
// Used by	    SignalR when a client invokes a Hub method  	Controllers, services, background services
// Provides	    Context, Clients, Groups                    	Clients, Groups
// Example	    JoinWorkspace()	                                Notify members that a transaction was created
