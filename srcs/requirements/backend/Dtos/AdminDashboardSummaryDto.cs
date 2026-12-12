namespace backend.Dtos;

public class AdminDashboardSummaryDto
{
    public int TotalUsers { get; set; }
    public int ActiveAccounts { get; set; }
    public int SuspendedAccounts { get; set; }
    public int BannedAccounts { get; set; }
    public int TotalWorkspaces { get; set; }
    public decimal AverageMembersPerWorkspace { get; set; }
    public int ActiveSharedGoals { get; set; }
    public decimal GoalCompletionRatePercent { get; set; }
}
