using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace backend.Services;

internal static class DashboardPdfStyle
{
    internal const string Navy = "#172554";
    internal const string NavyLight = "#1E3A5F";
    internal const string Gold = "#D6A84B";
    internal const string Background = "#F4F6FA";
    internal const string TextColor = "#243047";
    internal const string Muted = "#64748B";
    internal const string BorderColor = "#E2E8F0";

    internal static readonly string[] ChartColors =
    [
        Gold,
        "#2563EB",
        "#0F766E",
        "#9333EA",
        "#EA580C",
        "#0891B2",
        "#64748B",
        "#DB2777"
    ];

    internal static (DateTimeOffset GeneratedAt, string TimeZoneLabel) ResolveGeneratedAt(
        string? timeZoneId)
    {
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

        return (generatedAt, timeZoneLabel);
    }

    internal static void ComposeHeader(
        IContainer container,
        string title,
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
                        brand.Item().Text("MR. KRABS")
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
                            .Text(title)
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

    internal static void ComposeFooter(
        IContainer container,
        DateTimeOffset generatedAt,
        string timeZoneLabel,
        string reportNotice)
    {
        container.PaddingTop(8)
            .BorderTop(1).BorderColor(BorderColor)
            .Row(row =>
            {
                row.RelativeItem().AlignMiddle()
                    .Text(text =>
                    {
                        text.Span("MR. KRABS").Bold().FontColor(Navy);
                        text.Span($"  |  {reportNotice}").FontColor(Muted);
                    });

                row.AutoItem().AlignMiddle()
                    .Text(text =>
                    {
                        text.Span("Generated ").FontColor(Muted);
                        text.Span($"{generatedAt:dd MMM yyyy, HH:mm} {timeZoneLabel}")
                            .FontColor(Muted);
                        text.Span("     Page ").FontColor(Muted);
                        text.CurrentPageNumber();
                        text.Span(" of ").FontColor(Muted);
                        text.TotalPages();
                    });
            });
    }

    internal static void ComposeMetricCard(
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

    internal static void ComposeSection(
        IContainer container,
        string title,
        IReadOnlyList<string> headings,
        IEnumerable<string[]> rows)
    {
        container.Column(column =>
        {
            column.Item().PaddingBottom(5).Row(row =>
            {
                row.ConstantItem(4).Height(16).Background(Gold);

                row.RelativeItem().PaddingLeft(8)
                    .Text(title)
                    .FontSize(12)
                    .Bold()
                    .FontColor(Navy);
            });

            column.Item().Table(table =>
            {
                table.ColumnsDefinition(columns =>
                {
                    foreach (var heading in headings)
                        columns.RelativeColumn(Math.Clamp(heading.Length, 8, 20));
                });

                table.Header(header =>
                {
                    foreach (var heading in headings)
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
                foreach (var values in rows)
                {
                    var background = rowIndex++ % 2 == 0 ? "#FFFFFF" : Background;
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
}
