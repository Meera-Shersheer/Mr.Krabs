using System.Data;
using System.Text.Json;
using backend.Data;
using backend.Models;
using Microsoft.EntityFrameworkCore;

namespace backend.Privacy;

public sealed class PersonalDataExportService(AppDbContext context)
{
    internal async Task<PrivacyResult> ExportAsync(ApplicationUser caller)
    {
        try
        {
            await using var transaction = await context.Database.BeginTransactionAsync(IsolationLevel.Serializable);
            var userId = caller.Id;
            var account = await context.Users.Where(user => user.Id == userId)
                .Select(user => new { user.Id, user.UserName, user.FullName, user.Email, user.EmailConfirmed, user.PhoneNumber })
                .SingleOrDefaultAsync();
            if (account is null)
                return PrivacyResult.NotFound("Account not found.");

            var membershipQuery = context.WorkspaceMembers.Where(member => member.UserId == userId);
            var workspaceIds = membershipQuery.Select(member => member.WorkspaceId);
            var memberships = await membershipQuery.Select(member => new
            {
                member.WorkspaceId,
                WorkspaceName = member.Workspace.Name,
                member.Role,
                member.JoinedAt
            }).ToListAsync();

            var invitations = await context.WorkspaceInvitations
                .Where(invitation => invitation.InviterUserId == userId ||
                    (account.Email != null && invitation.InviteeEmail.ToUpper() == account.Email.ToUpper()))
                .Select(invitation => new
                {
                    invitation.Id, invitation.WorkspaceId, invitation.Status, invitation.CreatedAt,
                    SentByYou = invitation.InviterUserId == userId
                }).ToListAsync();

            // Received text is already visible to this recipient. Outgoing records expose only metadata.
            var notifications = await context.Notifications
                .Where(notification => notification.RecipientUserId == userId || notification.ActorUserId == userId)
                .Select(notification => new
                {
                    notification.Id, notification.CreatedAt,
                    Received = notification.RecipientUserId == userId,
                    SentByYou = notification.ActorUserId == userId,
                    Message = notification.RecipientUserId == userId ? notification.Msg : null,
                    Read = notification.RecipientUserId == userId ? (bool?)notification.IsRead : null
                }).ToListAsync();

            var categories = await context.Categories.Where(row =>
                row.CreatedByUserId == userId && workspaceIds.Contains(row.WorkspaceId))
                .Select(row => new { row.Id, row.WorkspaceId, row.Name }).ToListAsync();
            var transactions = await context.Transactions.Where(row =>
                row.CreatedByUserId == userId && workspaceIds.Contains(row.WorkspaceId))
                .Select(row => new { row.Id, row.WorkspaceId, row.Name, row.Amount, row.Date, row.Type, row.CategoryId })
                .ToListAsync();
            var budgets = await context.Budgets.Where(row =>
                row.CreatedByUserId == userId && workspaceIds.Contains(row.WorkspaceId))
                .Select(row => new { row.Id, row.WorkspaceId, row.CategoryId, row.MonthlyLimit, row.Date })
                .ToListAsync();
            var savingGoals = await context.SavingGoals.Where(row =>
                row.CreatedByUserId == userId && workspaceIds.Contains(row.WorkspaceId))
                .Select(row => new { row.Id, row.WorkspaceId, row.Name, row.TargetAmount, row.SavedAmount })
                .ToListAsync();
            var contributions = await context.SavingGoalContributions.Where(row =>
                row.CreatedByUserId == userId && workspaceIds.Contains(row.SavingGoal.WorkspaceId))
                .Select(row => new { row.Id, row.SavingGoalId, row.Amount, row.Date }).ToListAsync();
            await transaction.CommitAsync();

            var report = new
            {
                purpose = "Personal data report",
                account,
                memberships,
                invitations,
                notifications,
                financialRecords = new { categories, transactions, budgets, savingGoals, contributions }
            };
            return PrivacyResult.Success(JsonSerializer.SerializeToUtf8Bytes(report, new JsonSerializerOptions
            {
                WriteIndented = true,
                Converters = { new System.Text.Json.Serialization.JsonStringEnumConverter() }
            }));
        }
        catch (Exception error) when (error.GetBaseException() is Microsoft.Data.SqlClient.SqlException { Number: 1205 })
        {
            return PrivacyResult.Conflict("Personal data export conflicted with another operation. Please retry.");
        }
    }
}
