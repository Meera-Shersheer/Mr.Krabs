// using Microsoft.EntityFrameworkCore;
// using Microsoft.AspNetCore.Identity;
// using Microsoft.AspNetCore.Authorization;
// using Microsoft.AspNetCore.SignalR;
// using backend.Data;
// using backend.Models;

// namespace backend.Hubs;

// [Authorize] // access to this hub requires an authenticated user
// public class SavingGoalHub : Hub // Hub handles communication initiated through a Hub connection
// {
//     private readonly AppDbContext _context;
// 	private readonly UserManager<ApplicationUser> _userManager;


//     public SavingGoalHub(AppDbContext context, UserManager<ApplicationUser> userManager)
//     {
//         _context = context;
// 		_userManager = userManager;
//     }

//     public async Task JoinSavingGoal(int id)
//     {
//         // Context.UserIdentifier is the same as User used in the controller (authenticated user)
//         // Identifies the authenticated user.
// 		var currentUser = await _userManager.GetUserAsync(Context.User);
// 		if (currentUser is null)
// 			throw new HubException("Unauthorized");  

//         // Checks whether the user belongs to the requested saving goal.
//         // Context.ConnectionAborted is a cancellation token. If the connection is terminated 
//         // while the database query is running, EF Core can cancel the operation.
//         var isMember = await _context.UserSavingGoals
//         .AnyAsync(s => s.SavingGoalId == id
//             && s.ApplicationUserId == currentUser.Id,
//             Context.ConnectionAborted);
//         if (isMember is false)
//             throw new HubException("You are not a member of this saving goal.");

//         // Adds the current connection to the SignalR group. 
//         await Groups.AddToGroupAsync(Context.ConnectionId, $"savinggoal_{id}");
//     }
// }


// // why inherit from Hub?
// // Because SignalR provides functionality that you would otherwise have to implement yourself.
// // For example, the Hub class gives you access to:

// // Property	      What it gives you
// // Clients	      Access to connected clients so you can send them messages.
// // Context	      Information about the current connection and user.
// // Groups	      Functionality to add/remove connections from groups.

// // Think of Hub as a communication endpoint that supports two-way communication.
// // - Frontend → Backend: The frontend can invoke methods on your hub.
// // - Backend → Frontend: Your backend can send messages to connected clients.
// // Unlike ordinary REST API requests, SignalR allows an ongoing connection through which messages can travel in both directions.

// // Controller action → Invoked through an HTTP request.
// // Hub method → Invoked through a SignalR connection.

// // Who establishes the SignalR connection?
// // The frontend establishes it. SignalR's JavaScript client initiates the connection to your ASP.NET Core backend.
// // Your backend exposes the hub endpoint, but it doesn't independently create connections for users.

// // Context.ConnectionAborted: Its type is CancellationToken.
// // Think of a CancellationToken as a signal that tells an operation:
// // The thing that requested this operation is no longer interested in waiting for it. 
// // You can stop working if possible.


// // 	            SavingGoalHub	                                IHubContext<SavingGoalHub>
// // Purpose	    Handle client-to-server Hub calls	            Send messages from outside the Hub
// // Used by	    SignalR when a client invokes a Hub method  	Controllers, services, background services
// // Provides	    Context, Clients, Groups                    	Clients, Groups
// // Example	    JoinSavingGoal()	                            Notify members that a contribution was added