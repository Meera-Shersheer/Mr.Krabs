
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
    private const string Brand = "MR. KRABS";

    private const string Navy = "#172554";
    private const string NavyLight = "#1E3A5F";
    private const string Gold = "#D6A84B";
    private const string Background = "#F4F6FA";
    private const string TextColor = "#243047";
    private const string Muted = "#64748B";
    private const string BorderColor = "#E2E8F0";

    private static readonly string[] ChartColors =
    [
        "#D6A84B",
        "#2563EB",
        "#0F766E",
        "#9333EA",
        "#EA580C",
        "#0891B2",
        "#64748B",
        "#DB2777"
    ];

    internal static byte[] WriteCsv(
        AdminDashboardSummaryDto summary,
        AdminDashboardSpendingDto spending,
        IReadOnlyList<AdminWorkspaceDetailsDto> workspaces)
    {
        var csv = new StringBuilder();

        void Row(params string[] cells) =>
            csv.AppendJoin(',', cells.Select(CsvHelper.SafeText)).Append("\r\n");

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

    internal static byte[] WritePdf(
        AdminDashboardSummaryDto summary,
        AdminDashboardSpendingDto spending,
        IReadOnlyList<AdminWorkspaceDetailsDto> workspaces,
        string? timeZoneId)
    {
        QuestPDF.Settings.License ??= LicenseType.Community;

        var generatedAt = DateTimeOffset.UtcNow;
        var timeZoneLabel = "UTC";

        if (!string.IsNullOrWhiteSpace(timeZoneId))
{
        try
        {
            var timeZone = TimeZoneInfo.FindSystemTimeZoneById(timeZoneId);
            generatedAt = TimeZoneInfo.ConvertTime(generatedAt, timeZone);
            timeZoneLabel = timeZone.Id;
        }
        catch (TimeZoneNotFoundException)
        {
            // Keep UTC as the fallback.
        }
        catch (InvalidTimeZoneException)
        {
            // Keep UTC as the fallback.
        }

}



        var sections = BuildSections(summary, spending, workspaces).ToList();

        return Document.Create(document => document.Page(page =>
        {
            page.Size(PageSizes.A4.Landscape());
            page.MarginHorizontal(34);
            page.MarginVertical(28);

            page.PageColor(Colors.White);
            page.DefaultTextStyle(style =>
                style.FontFamily("Lato")
                    .FontSize(9)
                    .FontColor(TextColor));

            page.Header().Element(container =>
                ComposeHeader(container, generatedAt, timeZoneLabel));

            page.Content().PaddingVertical(16).Column(column =>
            {
                column.Spacing(18);

                column.Item().Element(container =>
                    ComposeSummaryCards(container, summary, spending));

                column.Item().Element(container =>
                    ComposeSpendingChart(container, spending));

                foreach (var section in sections)
                {
                    column.Item().Element(container =>
                        ComposeSection(container, section));
                }
            });

            page.Footer().PaddingTop(8)
                .BorderTop(1).BorderColor(BorderColor)
                .Row(row =>
                {
                    row.RelativeItem().AlignMiddle()
                        .Text(text =>
                        {
                            text.Span(Brand).Bold().FontColor(Navy);
                            text.Span("  |  Confidential administrative report")
                                .FontColor(Muted);
                        });

                    row.AutoItem().AlignMiddle()
                        .Text(text =>
                        {
                            text.Span("Generated ")
                                .FontColor(Muted);
                            text.Span($"Generated {generatedAt:dd MMM yyyy, HH:mm} {timeZoneLabel}")
                                .FontColor(Muted);

                            text.Span("     Page ")
                                .FontColor(Muted);
                            text.CurrentPageNumber();
                            text.Span(" of ").FontColor(Muted);
                            text.TotalPages();
                        });
                });
        })).GeneratePdf();
    }

    private static void ComposeHeader(
    IContainer container,
    DateTimeOffset generatedAt,
    string timeZoneLabel)
    {
        container.Column(column =>
        {
            column.Item().Background(Navy).PaddingHorizontal(20)
                .PaddingVertical(14).Row(row =>
                {
                    row.RelativeItem().Column(brand =>
                    {
                        brand.Item().Text(Brand)
                            .FontSize(19)
                            .Bold()
                            .FontColor(Gold);

                        brand.Item().Text("FINANCIAL MANAGEMENT PLATFORM")
                            .FontSize(7)
                            .SemiBold()
                            .FontColor(Colors.White);
                    });

                    row.AutoItem().AlignMiddle().Column(report =>
                    {
                        report.Item().AlignRight()
                            .Text(Title)
                            .FontSize(13)
                            .SemiBold()
                            .FontColor(Colors.White);

                        report.Item().AlignRight()
                            .Text($"Generated {generatedAt:dd MMM yyyy, HH:mm} {timeZoneLabel}")
                            .FontSize(8)
                            .FontColor("#CBD5E1");
                    });
                });

            column.Item().Height(3).Background(Gold);
        });
    }

    private static void ComposeSummaryCards(
        IContainer container,
        AdminDashboardSummaryDto summary,
        AdminDashboardSpendingDto spending)
    {
        var metrics = new[]
        {
            ("TOTAL USERS", FormatCount(summary.TotalUsers)),
            ("ACTIVE ACCOUNTS", FormatCount(summary.ActiveAccounts)),
            ("WORKSPACES", FormatCount(summary.TotalWorkspaces)),
            ("TOTAL EXPENSES", FormatAmount(spending.TotalExpenses))
        };

        container.Column(column =>
        {
            column.Item().Text("Platform at a glance")
                .FontSize(13).Bold().FontColor(Navy);

            column.Item().PaddingTop(8).Row(row =>
            {
                foreach (var metric in metrics)
                {
                    row.RelativeItem().PaddingRight(8).Element(card =>
                        ComposeMetricCard(card, metric.Item1, metric.Item2));
                }
            });
        });
    }

    private static void ComposeMetricCard(
        IContainer container,
        string label,
        string value)
    {
        container.Background(Background)
            .BorderLeft(3).BorderColor(Gold)
            .PaddingHorizontal(12)
            .PaddingVertical(10)
            .Column(column =>
            {
                column.Item().Text(label)
                    .FontSize(7)
                    .SemiBold()
                    .FontColor(Muted);

                column.Item().PaddingTop(4).Text(value)
                    .FontSize(16)
                    .Bold()
                    .FontColor(Navy);
            });
    }

    private static void ComposeSpendingChart(
        IContainer container,
        AdminDashboardSpendingDto spending)
    {
        var data = GetSpendingChartData(spending);

        container.Border(1).BorderColor(BorderColor)
            .Padding(14).Column(column =>
            {
                column.Item().Text("Platform spending by category")
                    .FontSize(13).Bold().FontColor(Navy);

                column.Item().PaddingTop(3)
                    .Text($"Total expenses: {FormatAmount(spending.TotalExpenses)}")
                    .FontSize(9).FontColor(Muted);

                if (data.Count == 0 || spending.TotalExpenses <= 0)
                {
                    column.Item().PaddingVertical(18).AlignCenter()
                        .Text("No expense data is available yet.")
                        .FontColor(Muted);
                    return;
                }

                column.Item().PaddingTop(10).Row(row =>
                {
                    row.RelativeItem(1).AlignCenter()
                        .Height(175).Svg(BuildDonutSvg(data))
                        .FitArea();

                    row.RelativeItem(1).AlignMiddle().Column(legend =>
                    {
                        for (var i = 0; i < data.Count; i++)
                        {
                            var item = data[i];
                            var color = ChartColors[i % ChartColors.Length];

                            legend.Item().PaddingVertical(4).Row(entry =>
                            {
                                entry.ConstantItem(10).Height(10)
                                    .Background(color);

                                entry.RelativeItem().PaddingLeft(8)
                                    .Text(item.Name)
                                    .FontSize(9)
                                    .FontColor(TextColor);

                                entry.AutoItem()
                                    .Text(FormatPercentage(item.Percentage))
                                    .FontSize(9)
                                    .SemiBold()
                                    .FontColor(Navy);
                            });
                        }
                    });
                });
            });
    }

    private static List<ChartCategory> GetSpendingChartData(
        AdminDashboardSpendingDto spending)
    {
        var data = spending.Categories
            .Where(category => category.Amount > 0)
            .Select(category => new ChartCategory(
                category.Name,
                category.Amount,
                category.Percentage))
            .ToList();

        if (spending.Others is { Amount: > 0 } others)
        {
            data.Add(new ChartCategory(
                "Others",
                others.Amount,
                others.Percentage));
        }

        return data;
    }

    private static string BuildDonutSvg(
        IReadOnlyList<ChartCategory> data)
    {
        var total = data.Sum(item => item.Amount);

        if (total <= 0)
            return "<svg xmlns=\"http://www.w3.org/2000/svg\" width=\"200\" height=\"200\"/>";

        const double center = 100;
        const double radius = 72;
        const double strokeWidth = 24;

        var circumference = 2 * Math.PI * radius;
        var offset = 0d;

        var svg = new StringBuilder();

        svg.Append(
            "<svg xmlns=\"http://www.w3.org/2000/svg\" width=\"200\" height=\"200\" viewBox=\"0 0 200 200\">");

        svg.Append(
            $"<circle cx=\"{center}\" cy=\"{center}\" r=\"{radius}\" " +
            $"fill=\"none\" stroke=\"#E9EEF5\" stroke-width=\"{strokeWidth}\"/>");

        for (var i = 0; i < data.Count; i++)
        {
            var fraction = (double)(data[i].Amount / total);
            var segmentLength = circumference * fraction;
            var remainingLength = circumference - segmentLength;
            var color = ChartColors[i % ChartColors.Length];

            svg.Append(
                $"<circle cx=\"{center}\" cy=\"{center}\" r=\"{radius}\" " +
                $"fill=\"none\" stroke=\"{color}\" stroke-width=\"{strokeWidth}\" " +
                $"stroke-dasharray=\"{SvgNumber(segmentLength)} {SvgNumber(remainingLength)}\" " +
                $"stroke-dashoffset=\"-{SvgNumber(offset)}\" " +
                "transform=\"rotate(-90 100 100)\"/>");

            offset += segmentLength;
        }

        svg.Append("</svg>");
        return svg.ToString();
    }

    private static void ComposeSection(
        IContainer container,
        ReportSection section)
    {
        container.Column(column =>
        {
            column.Item().PaddingBottom(5).Row(row =>
            {
                row.ConstantItem(4).Height(16).Background(Gold);

                row.RelativeItem().PaddingLeft(8)
                    .Text(section.Title)
                    .FontSize(12)
                    .Bold()
                    .FontColor(Navy);
            });

            column.Item().Table(table =>
            {
                table.ColumnsDefinition(columns =>
                {
                    foreach (var heading in section.Headings)
                    {
                        columns.RelativeColumn(
                            Math.Clamp(heading.Length, 8, 20));
                    }
                });

                table.Header(header =>
                {
                    foreach (var heading in section.Headings)
                    {
                        header.Cell()
                            .Background(NavyLight)
                            .PaddingVertical(7)
                            .PaddingHorizontal(6)
                            .Text(heading)
                            .FontSize(8)
                            .Bold()
                            .FontColor(Colors.White);
                    }
                });

                var rowIndex = 0;

                foreach (var values in section.Rows)
                {
                    var background = rowIndex++ % 2 == 0
                        ? "#FFFFFF"
                        : Background;

                    foreach (var value in values)
                    {
                        table.Cell()
                            .Background(background)
                            .BorderBottom(0.5f)
                            .BorderColor(BorderColor)
                            .PaddingVertical(6)
                            .PaddingHorizontal(6)
                            .Text(value)
                            .FontSize(8)
                            .FontColor(TextColor);
                    }
                }
            });
        });
    }

    private static IEnumerable<ReportSection> BuildSections(
        AdminDashboardSummaryDto summary,
        AdminDashboardSpendingDto spending,
        IReadOnlyList<AdminWorkspaceDetailsDto> workspaces)
    {
        yield return new ReportSection("Key metrics",
            ["Metric", "Value"],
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
            .Select(category => new[]
            {
                category.Name,
                FormatAmount(category.Amount),
                FormatPercentage(category.Percentage)
            })
            .ToList();

        if (spending.Others is { } others)
        {
            categories.Add([
                "Others (grouped)",
                FormatAmount(others.Amount),
                FormatPercentage(others.Percentage)
            ]);
        }

        yield return new ReportSection(
            "Expenses by category",
            ["Category", "Amount", "Share"],
            categories);

        if (spending.Others is { } breakdown)
        {
            yield return new ReportSection(
                "Others breakdown",
                ["Category", "Amount", "Share"],
                breakdown.Breakdown.Select(category => new[]
                {
                    category.Name,
                    FormatAmount(category.Amount),
                    FormatPercentage(category.Percentage)
                }));
        }

        yield return new ReportSection(
            "Workspaces",
            ["ID", "Workspace", "Type", "Owner", "Members", "Active shared goals", "Created"],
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

        yield return new ReportSection(
            "Workspace participation",
            ["Workspace ID", "Workspace", "Member", "Role", "Share"],
            workspaces.SelectMany(details => details.Members.Select(member => new[]
            {
                FormatCount(details.Workspace.Id),
                details.Workspace.Name,
                member.Name,
                member.Role.ToString(),
                FormatPercentage(member.ParticipationPercentage)
            })));
    }

    private static string FormatCount(int value) =>
        value.ToString(CultureInfo.InvariantCulture);

    private static string FormatAmount(decimal value) =>
        value.ToString("N2", CultureInfo.InvariantCulture);

    private static string FormatPercentage(decimal value) =>
        FormatAmount(value) + "%";

    private static string SvgNumber(double value) =>
        value.ToString("0.###", CultureInfo.InvariantCulture);

    private sealed record ChartCategory(
        string Name,
        decimal Amount,
        decimal Percentage);

    private sealed record ReportSection(
        string Title,
        string[] Headings,
        IEnumerable<string[]> Rows);
}
