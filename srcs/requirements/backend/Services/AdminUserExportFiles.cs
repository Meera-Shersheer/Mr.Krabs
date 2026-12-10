using System.Globalization;
using System.Text;
using backend.Dtos;

namespace backend.Services;

internal static class AdminUserExportFiles
{
    internal static byte[] WriteCsv(IReadOnlyList<AdminUserExportRowDto> users)
    {
        var csv = new StringBuilder();
        void Row(params string[] cells) => csv.AppendJoin(',', cells).Append("\r\n");

        Row("User ID", "Name", "Email", "Role", "Account Status", "Workspace Count",
            "Number of Shared Goals", "Last Active Date", "Created Date");

        // The current schema has no account status or user activity and creation dates.
        foreach (var user in users)
        {
            Row(CsvHelper.SafeText(user.UserId), CsvHelper.SafeText(user.Name), CsvHelper.SafeText(user.Email),
                user.Role, "", user.WorkspaceCount.ToString(CultureInfo.InvariantCulture),
                user.SharedGoalCount.ToString(CultureInfo.InvariantCulture), "", "");
        }

        return Encoding.UTF8.GetBytes(csv.ToString());
    }
}
