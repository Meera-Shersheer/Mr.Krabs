using System.Globalization;
using System.Text;
using backend.Dtos;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace backend.Services;

internal static class AdminDashboardExportFiles
{
    private const string Title = "Admin Dashboard Report";

    internal static byte[] WriteCsv(AdminDashboardSummaryDto summary, AdminDashboardSpendingDto spending,
        IReadOnlyList<AdminWorkspaceDetailsDto> workspaces)
    {
        var csv = new StringBuilder();
        void Row(params string[] cells) => csv.AppendJoin(',', cells.Select(CsvHelper.SafeText)).Append("\r\n");

        Row(Title);
        foreach (var section in BuildSections(summary, spending, workspaces))
        {
            Row();
            Row(section.Title);
            Row(section.Headings);
            foreach (var row in section.Rows)
                Row(row);
        }
        return Encoding.UTF8.GetBytes(csv.ToString());
    }

    internal static byte[] WritePdf(AdminDashboardSummaryDto summary, AdminDashboardSpendingDto spending,
        IReadOnlyList<AdminWorkspaceDetailsDto> workspaces)
    {
        // This 42 project uses QuestPDF for learning under its Community license.
        QuestPDF.Settings.License ??= LicenseType.Community;
        var sections = BuildSections(summary, spending, workspaces);
        return Document.Create(document => document.Page(page =>
        {
            page.Size(PageSizes.A4.Landscape());
            page.Margin(36);
            page.DefaultTextStyle(style => style.FontSize(10).FontColor(Colors.Grey.Darken3));
            page.Header().PaddingBottom(14).Text(Title).FontSize(24).SemiBold();
            page.Content().Column(column =>
            {
                column.Spacing(16);
                foreach (var section in sections)
                {
                    column.Item().Column(block =>
                    {
                        block.Spacing(4);
                        block.Item().Text(section.Title).FontSize(13).SemiBold();
                        block.Item().Table(table =>
                        {
                            table.ColumnsDefinition(columns =>
                            {
                                foreach (var heading in section.Headings)
                                    columns.RelativeColumn();
                            });
                            table.Header(header =>
                            {
                                foreach (var heading in section.Headings)
                                    header.Cell().Background(Colors.Grey.Lighten3).Padding(5).Text(heading).SemiBold();
                            });
                            foreach (var row in section.Rows)
                            {
                                foreach (var cell in row)
                                    table.Cell().BorderBottom(0.5f).BorderColor(Colors.Grey.Lighten2).Padding(5).Text(cell);
                            }
                        });
                    });
                }
            });
            page.Footer().PaddingTop(10).AlignRight().Text(text =>
            {
                text.Span("Page ");
                text.CurrentPageNumber();
                text.Span(" of ");
                text.TotalPages();
            });
        })).GeneratePdf();
    }

    private static IEnumerable<ReportSection> BuildSections(AdminDashboardSummaryDto summary, AdminDashboardSpendingDto spending,
        IReadOnlyList<AdminWorkspaceDetailsDto> workspaces)
    {
        yield return new ReportSection("Key metrics", ["Metric", "Value"],
        [
            ["Total users", FormatCount(summary.TotalUsers)],
            ["Active accounts", FormatCount(summary.ActiveAccounts)],
            ["Suspended accounts", FormatCount(summary.SuspendedAccounts)],
            ["Banned accounts", FormatCount(summary.BannedAccounts)],
            ["Total workspaces", FormatCount(summary.TotalWorkspaces)],
            ["Average members per workspace", FormatAmount(summary.AverageMembersPerWorkspace)],
            ["Active shared goals", FormatCount(summary.ActiveSharedGoals)],
            ["Goal completion rate (all time)", FormatPercentage(summary.GoalCompletionRatePercent)],
            ["Total expenses", FormatAmount(spending.TotalExpenses)],
            ["Others threshold", FormatPercentage(spending.OthersThresholdPercent)]
        ]);

        var categories = spending.Categories
            .Select(category => new[] { category.Name, FormatAmount(category.Amount), FormatPercentage(category.Percentage) })
            .ToList();
        if (spending.Others is { } others)
            categories.Add(["Others (grouped)", FormatAmount(others.Amount), FormatPercentage(others.Percentage)]);

        yield return new ReportSection("Expenses by category", ["Category", "Amount", "Share"], categories);
        if (spending.Others is { } breakdown)
        {
            yield return new ReportSection("Others breakdown", ["Category", "Amount", "Share"],
                breakdown.Breakdown.Select(category => new[]
                {
                    category.Name, FormatAmount(category.Amount), FormatPercentage(category.Percentage)
                }));
        }

        yield return new ReportSection("Workspaces", ["ID", "Workspace", "Type", "Owner", "Members", "Active shared goals", "Created"],
            workspaces.Select(details =>
            {
                var workspace = details.Workspace;
                return new[]
                {
                    FormatCount(workspace.Id),
                    workspace.Name,
                    workspace.Type.ToString(),
                    workspace.Owner?.Name ?? "",
                    FormatCount(workspace.MemberCount),
                    FormatCount(workspace.ActiveSharedGoals),
                    workspace.CreatedAt.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)
                };
            }));

        yield return new ReportSection("Workspace participation", ["Workspace ID", "Workspace", "Member", "Role", "Share"],
            workspaces.SelectMany(details => details.Members.Select(member => new[]
            {
                FormatCount(details.Workspace.Id),
                details.Workspace.Name,
                member.Name,
                member.Role.ToString(),
                FormatPercentage(member.ParticipationPercentage)
            })));
    }

    private static string FormatCount(int value) => value.ToString(CultureInfo.InvariantCulture);

    private static string FormatAmount(decimal value) => value.ToString("F2", CultureInfo.InvariantCulture);

    private static string FormatPercentage(decimal value) => FormatAmount(value) + "%";

    private sealed record ReportSection(string Title, string[] Headings, IEnumerable<string[]> Rows);
}
