using System.Globalization;
using System.Text;
using backend.Dtos;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace backend.Services;

internal static class DashboardReportFiles
{
    private const string PdfTitle = "Financial Dashboard Report";
    private const string IncomeColor = "#0F9D6E";
    private const string ExpenseColor = "#D92D20";
    private const string BalanceColor = "#1570EF";
    private const double ChartWidth = 640;
    private const double ChartHeight = 260;
    private const double PlotLeft = 58;
    private const double PlotTop = 16;
    private const double PlotRight = 12;
    private const double PlotBottom = 42;

    public static byte[] WriteCsv(DashboardReportDto report, string? selectedCategoryName)
    {
        var csv = new StringBuilder();
        void Row(params string[] cells) => csv.AppendJoin(',', cells).Append("\r\n");

        Row("Mr.Krab$ - Dashboard Report");
        Row();
        Row("Report Information");
        Row("Start Date", FormatDate(report.StartDate));
        Row("End Date", FormatDate(report.EndDate));
        Row("Category", selectedCategoryName is null ? "All Categories" : CsvHelper.SafeText(selectedCategoryName));
        if (selectedCategoryName is not null)
        {
            Row("Transactions and Running Balance Scope", "Selected Category");
            Row("Balance and Savings Scope", "Entire Workspace");
        }

        var summary = report.Summary;
        Row();
        Row("Financial Summary");
        Row("Description", "Amount");
        Row("Total Income", FormatMoney(summary.TotalIncome));
        Row("Total Expenses", FormatMoney(summary.TotalExpenses));
        Row("Total Balance", FormatMoney(summary.TotalBalance));
        Row("Total Savings", FormatMoney(summary.TotalSavings));
        Row("Available to Spend", FormatMoney(summary.AvailableToSpend));

        Row();
        Row("Financial Overview");
        Row("Period Start", "Period End", "Income", "Expenses", "Running Balance");
        for (var i = 0; i < report.Charts.IncomeVsExpenses.Count; i++)
        {
            var period = report.Charts.IncomeVsExpenses[i];
            Row(FormatDate(period.StartDate), FormatDate(period.EndDate), FormatMoney(period.Income),
                FormatMoney(period.Expense), FormatMoney(report.Charts.RunningBalance[i].Balance));
        }

        Row();
        Row("Expenses by Category");
        Row("Category", "Amount", "Percentage");
        foreach (var category in report.Charts.ExpensesByCategory)
            Row(CsvHelper.SafeText(category.Name), FormatMoney(category.Expense), FormatPercentage(category.Percentage));

        var insights = report.ActivityInsights;
        var top = insights.TopSpendingCategory;
        Row();
        Row("Activity Insights");
        Row("Insight", "Value");
        Row("Top Spending Category", top is null ? "None" : CsvHelper.SafeText(top.Name));
        Row("Top Spending Amount", FormatMoney(top?.Expense ?? 0m));
        Row("Top Spending Percentage", FormatPercentage(top?.Percentage ?? 0m));
        Row("Completed Saving Goals", insights.CompletedSavingGoals.ToString(CultureInfo.InvariantCulture));
        Row("Active Saving Goals", insights.ActiveSavingGoals.ToString(CultureInfo.InvariantCulture));
        Row("Budgets on Track", insights.BudgetsOnTrack.ToString(CultureInfo.InvariantCulture));
        Row("Total Transactions", insights.TransactionCount.ToString(CultureInfo.InvariantCulture));
        Row("Total Categories", insights.CategoryCount.ToString(CultureInfo.InvariantCulture));
        return Encoding.UTF8.GetBytes(csv.ToString());
    }

    public static byte[] WritePdf(
        DashboardReportDto report,
        string? selectedCategoryName,
        string? timeZoneId)
    {
        QuestPDF.Settings.License ??= LicenseType.Community;
        var (generatedAt, timeZoneLabel) = DashboardPdfStyle.ResolveGeneratedAt(timeZoneId);
        var sections = BuildPdfSections(report, selectedCategoryName).ToList();

        return Document.Create(document => document.Page(page =>
        {
            page.Size(PageSizes.A4.Landscape());
            page.MarginHorizontal(34);
            page.MarginVertical(28);
            page.PageColor(Colors.White);
            page.DefaultTextStyle(style =>
                style.FontFamily("Lato")
                    .FontSize(9)
                    .FontColor(DashboardPdfStyle.TextColor));

            page.Header().Element(container =>
                DashboardPdfStyle.ComposeHeader(
                    container, PdfTitle, generatedAt, timeZoneLabel));

            page.Content().PaddingVertical(16).Column(column =>
            {
                column.Spacing(18);
                column.Item().Element(container => ComposeSummaryCards(container, report));
                column.Item().Row(row =>
                {
                    row.RelativeItem().PaddingRight(8)
                        .Element(container => ComposeIncomeExpenseChart(container, report));
                    row.RelativeItem().PaddingLeft(8)
                        .Element(container => ComposeRunningBalanceChart(container, report));
                });
                column.Item().Element(container => ComposeExpensesChart(container, report));

                foreach (var section in sections)
                {
                    column.Item().Element(container =>
                        DashboardPdfStyle.ComposeSection(
                            container, section.Title, section.Headings, section.Rows));
                }
            });

            page.Footer().Element(container =>
                DashboardPdfStyle.ComposeFooter(
                    container, generatedAt, timeZoneLabel, "Personal workspace report"));
        })).GeneratePdf();
    }

    private static void ComposeSummaryCards(IContainer container, DashboardReportDto report)
    {
        var summary = report.Summary;
        var metrics = new[]
        {
            ("TOTAL INCOME", FormatPdfMoney(summary.TotalIncome)),
            ("TOTAL EXPENSES", FormatPdfMoney(summary.TotalExpenses)),
            ("WORKSPACE BALANCE", FormatPdfMoney(summary.TotalBalance)),
            ("TOTAL SAVINGS", FormatPdfMoney(summary.TotalSavings)),
            ("AVAILABLE TO SPEND", FormatPdfMoney(summary.AvailableToSpend))
        };

        container.Column(column =>
        {
            column.Item().Text("Financial summary")
                .FontSize(13).Bold().FontColor(DashboardPdfStyle.Navy);

            column.Item().PaddingTop(8).Row(row =>
            {
                foreach (var metric in metrics)
                {
                    row.RelativeItem().PaddingRight(8).Element(card =>
                        DashboardPdfStyle.ComposeMetricCard(card, metric.Item1, metric.Item2));
                }
            });
        });
    }

    private static void ComposeIncomeExpenseChart(
        IContainer container,
        DashboardReportDto report)
    {
        var periods = report.Charts.IncomeVsExpenses;

        container.Border(1).BorderColor(DashboardPdfStyle.BorderColor)
            .Padding(14).Column(column =>
            {
                column.Item().Text("Income vs expenses")
                    .FontSize(13).Bold().FontColor(DashboardPdfStyle.Navy);

                column.Item().PaddingTop(8).Row(row =>
                {
                    ComposeLegendItem(row, IncomeColor, "Income");
                    ComposeLegendItem(row, ExpenseColor, "Expenses");
                });

                if (periods.Count == 0)
                {
                    column.Item().PaddingVertical(18).AlignCenter()
                        .Text("No income or expenses are available for this period.")
                        .FontColor(DashboardPdfStyle.Muted);
                    return;
                }

                column.Item().PaddingTop(4)
                    .Height(190)
                    .Svg(BuildIncomeExpenseChartSvg(periods))
                    .FitArea();
            });
    }

    private static void ComposeRunningBalanceChart(
        IContainer container,
        DashboardReportDto report)
    {
        var points = report.Charts.RunningBalance;

        container.Border(1).BorderColor(DashboardPdfStyle.BorderColor)
            .Padding(14).Column(column =>
            {
                column.Item().Text("Running balance")
                    .FontSize(13).Bold().FontColor(DashboardPdfStyle.Navy);

                column.Item().PaddingTop(8).Row(row =>
                    ComposeLegendItem(row, BalanceColor, "Balance"));

                if (points.Count == 0)
                {
                    column.Item().PaddingVertical(18).AlignCenter()
                        .Text("No running balance data is available for this period.")
                        .FontColor(DashboardPdfStyle.Muted);
                    return;
                }

                column.Item().PaddingTop(4)
                    .Height(190)
                    .Svg(BuildRunningBalanceChartSvg(points))
                    .FitArea();
            });
    }

    private static void ComposeLegendItem(
        RowDescriptor row,
        string color,
        string label)
    {
        row.AutoItem().PaddingRight(12).Row(item =>
        {
            item.ConstantItem(9).Height(9).Background(color);
            item.AutoItem().PaddingLeft(5)
                .Text(label)
                .FontSize(8)
                .FontColor(DashboardPdfStyle.Muted);
        });
    }

    private static string BuildIncomeExpenseChartSvg(
        IReadOnlyList<DashboardPeriod> periods)
    {
        var maxValue = periods.Max(period => Math.Max(period.Income, period.Expense));
        if (maxValue <= 0)
            maxValue = 1;

        var svg = StartChartSvg();
        AppendChartFrame(
            svg,
            periods.Count,
            0,
            maxValue,
            index => FormatChartDate(periods[index].StartDate, periods.Count));

        var plotWidth = ChartWidth - PlotLeft - PlotRight;
        var plotHeight = ChartHeight - PlotTop - PlotBottom;
        var groupWidth = plotWidth / periods.Count;
        var barWidth = Math.Clamp(groupWidth * 0.32, 1.5, 16);
        var gap = barWidth * 0.2;

        for (var index = 0; index < periods.Count; index++)
        {
            var center = PlotLeft + (index + 0.5) * groupWidth;
            AppendBar(svg, center - barWidth - gap / 2, barWidth, periods[index].Income,
                maxValue, plotHeight, IncomeColor);
            AppendBar(svg, center + gap / 2, barWidth, periods[index].Expense,
                maxValue, plotHeight, ExpenseColor);
        }

        svg.Append("</svg>");
        return svg.ToString();
    }

    private static void AppendBar(
        StringBuilder svg,
        double x,
        double width,
        decimal value,
        decimal maxValue,
        double plotHeight,
        string color)
    {
        if (value <= 0)
            return;

        var height = (double)(value / maxValue) * plotHeight;
        var y = PlotTop + plotHeight - height;
        svg.Append(
            $"<rect x=\"{SvgNumber(x)}\" y=\"{SvgNumber(y)}\" " +
            $"width=\"{SvgNumber(width)}\" height=\"{SvgNumber(height)}\" " +
            $"rx=\"1.5\" fill=\"{color}\"/>");
    }

    private static string BuildRunningBalanceChartSvg(
        IReadOnlyList<BalancePoint> points)
    {
        var minValue = Math.Min(0, points.Min(point => point.Balance));
        var maxValue = Math.Max(0, points.Max(point => point.Balance));

        if (minValue == maxValue)
        {
            minValue -= 1;
            maxValue += 1;
        }
        else
        {
            var padding = (maxValue - minValue) * 0.08m;
            minValue -= padding;
            maxValue += padding;
        }

        var svg = StartChartSvg();
        AppendChartFrame(
            svg,
            points.Count,
            minValue,
            maxValue,
            index => FormatChartDate(points[index].Date, points.Count));

        var plotWidth = ChartWidth - PlotLeft - PlotRight;
        var plotHeight = ChartHeight - PlotTop - PlotBottom;
        var path = new StringBuilder();

        for (var index = 0; index < points.Count; index++)
        {
            var x = PlotLeft + (index + 0.5) * plotWidth / points.Count;
            var y = MapChartY(points[index].Balance, minValue, maxValue, plotHeight);
            path.Append(index == 0 ? "M " : " L ")
                .Append(SvgNumber(x))
                .Append(' ')
                .Append(SvgNumber(y));
        }

        svg.Append(
            $"<path d=\"{path}\" fill=\"none\" stroke=\"{BalanceColor}\" " +
            "stroke-width=\"3\" stroke-linecap=\"round\" stroke-linejoin=\"round\"/>");

        if (points.Count <= 32)
        {
            for (var index = 0; index < points.Count; index++)
            {
                var x = PlotLeft + (index + 0.5) * plotWidth / points.Count;
                var y = MapChartY(points[index].Balance, minValue, maxValue, plotHeight);
                svg.Append(
                    $"<circle cx=\"{SvgNumber(x)}\" cy=\"{SvgNumber(y)}\" r=\"2.5\" " +
                    $"fill=\"{BalanceColor}\"/>");
            }
        }

        svg.Append("</svg>");
        return svg.ToString();
    }

    private static StringBuilder StartChartSvg() =>
        new($"<svg xmlns=\"http://www.w3.org/2000/svg\" width=\"{SvgNumber(ChartWidth)}\" " +
            $"height=\"{SvgNumber(ChartHeight)}\" viewBox=\"0 0 {SvgNumber(ChartWidth)} {SvgNumber(ChartHeight)}\">");

    private static void AppendChartFrame(
        StringBuilder svg,
        int pointCount,
        decimal minValue,
        decimal maxValue,
        Func<int, string> dateLabel)
    {
        var plotWidth = ChartWidth - PlotLeft - PlotRight;
        var plotHeight = ChartHeight - PlotTop - PlotBottom;
        var range = maxValue - minValue;

        for (var tick = 0; tick <= 4; tick++)
        {
            var ratio = tick / 4d;
            var y = PlotTop + ratio * plotHeight;
            var value = maxValue - range * (decimal)ratio;
            svg.Append(
                $"<line x1=\"{SvgNumber(PlotLeft)}\" y1=\"{SvgNumber(y)}\" " +
                $"x2=\"{SvgNumber(ChartWidth - PlotRight)}\" y2=\"{SvgNumber(y)}\" " +
                $"stroke=\"{DashboardPdfStyle.BorderColor}\" stroke-width=\"1\"/>");
            svg.Append(
                $"<text x=\"{SvgNumber(PlotLeft - 7)}\" y=\"{SvgNumber(y + 4)}\" " +
                $"text-anchor=\"end\" font-family=\"Lato, sans-serif\" font-size=\"10\" " +
                $"fill=\"{DashboardPdfStyle.Muted}\">{FormatChartValue(value)}</text>");
        }

        var labelCount = Math.Min(6, pointCount);
        for (var labelIndex = 0; labelIndex < labelCount; labelIndex++)
        {
            var index = labelCount == 1
                ? 0
                : (int)Math.Round(labelIndex * (pointCount - 1d) / (labelCount - 1));
            var x = PlotLeft + (index + 0.5) * plotWidth / pointCount;
            var label = EscapeXml(dateLabel(index));
            svg.Append(
                $"<text x=\"{SvgNumber(x)}\" y=\"{SvgNumber(ChartHeight - 10)}\" " +
                $"text-anchor=\"middle\" font-family=\"Lato, sans-serif\" font-size=\"9\" " +
                $"fill=\"{DashboardPdfStyle.Muted}\">{label}</text>");
        }
    }

    private static double MapChartY(
        decimal value,
        decimal minValue,
        decimal maxValue,
        double plotHeight)
    {
        var ratio = (double)((maxValue - value) / (maxValue - minValue));
        return PlotTop + ratio * plotHeight;
    }

    private static string FormatChartDate(DateOnly date, int pointCount) =>
        date.ToString(pointCount > 18 ? "MMM yy" : "dd MMM", CultureInfo.InvariantCulture);

    private static string FormatChartValue(decimal value)
    {
        var absolute = Math.Abs(value);
        if (absolute >= 1_000_000)
            return (value / 1_000_000m).ToString("0.#", CultureInfo.InvariantCulture) + "m";
        if (absolute >= 1_000)
            return (value / 1_000m).ToString("0.#", CultureInfo.InvariantCulture) + "k";
        return value.ToString("0.#", CultureInfo.InvariantCulture);
    }

    private static string EscapeXml(string value) =>
        value.Replace("&", "&amp;").Replace("<", "&lt;").Replace(">", "&gt;");

    private static void ComposeExpensesChart(IContainer container, DashboardReportDto report)
    {
        var categories = report.Charts.ExpensesByCategory
            .Where(category => category.Expense > 0)
            .ToList();

        container.Border(1).BorderColor(DashboardPdfStyle.BorderColor)
            .Padding(14).Column(column =>
            {
                column.Item().Text("Expenses by category")
                    .FontSize(13).Bold().FontColor(DashboardPdfStyle.Navy);

                column.Item().PaddingTop(3)
                    .Text($"Total expenses: {FormatPdfMoney(report.Summary.TotalExpenses)}")
                    .FontSize(9).FontColor(DashboardPdfStyle.Muted);

                if (categories.Count == 0)
                {
                    column.Item().PaddingVertical(18).AlignCenter()
                        .Text("No expense data is available for this period.")
                        .FontColor(DashboardPdfStyle.Muted);
                    return;
                }

                column.Item().PaddingTop(10).Row(row =>
                {
                    row.RelativeItem(1).AlignCenter()
                        .Height(175).Svg(BuildDonutSvg(categories))
                        .FitArea();

                    row.RelativeItem(1).AlignMiddle().Column(legend =>
                    {
                        for (var i = 0; i < categories.Count; i++)
                        {
                            var category = categories[i];
                            var color = DashboardPdfStyle.ChartColors[
                                i % DashboardPdfStyle.ChartColors.Length];

                            legend.Item().PaddingVertical(4).Row(entry =>
                            {
                                entry.ConstantItem(10).Height(10).Background(color);
                                entry.RelativeItem().PaddingLeft(8)
                                    .Text(category.Name)
                                    .FontSize(9)
                                    .FontColor(DashboardPdfStyle.TextColor);
                                entry.AutoItem()
                                    .Text(FormatPercentage(category.Percentage))
                                    .FontSize(9)
                                    .SemiBold()
                                    .FontColor(DashboardPdfStyle.Navy);
                            });
                        }
                    });
                });
            });
    }

    private static string BuildDonutSvg(IReadOnlyList<CategoryTotal> categories)
    {
        var total = categories.Sum(category => category.Expense);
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
            $"<circle cx=\"{center}\" cy=\"{center}\" r=\"{radius}\" fill=\"none\" " +
            $"stroke=\"{DashboardPdfStyle.BorderColor}\" stroke-width=\"{strokeWidth}\"/>");

        for (var i = 0; i < categories.Count; i++)
        {
            var segmentLength = circumference * (double)(categories[i].Expense / total);
            var remainingLength = circumference - segmentLength;
            var color = DashboardPdfStyle.ChartColors[i % DashboardPdfStyle.ChartColors.Length];

            svg.Append(
                $"<circle cx=\"{center}\" cy=\"{center}\" r=\"{radius}\" " +
                $"fill=\"none\" stroke=\"{color}\" stroke-width=\"{strokeWidth}\" " +
                $"stroke-dasharray=\"{SvgNumber(segmentLength)} {SvgNumber(remainingLength)}\" " +
                $"stroke-dashoffset=\"-{SvgNumber(offset)}\" transform=\"rotate(-90 100 100)\"/>");
            offset += segmentLength;
        }

        svg.Append("</svg>");
        return svg.ToString();
    }

    private static IEnumerable<PdfSection> BuildPdfSections(
        DashboardReportDto report,
        string? selectedCategoryName)
    {
        yield return new PdfSection("Report details", ["Field", "Value"],
        [
            ["Start date", FormatPdfDate(report.StartDate)],
            ["End date", FormatPdfDate(report.EndDate)],
            ["Category", selectedCategoryName ?? "All categories"],
            ["Transaction and running balance scope", report.TransactionScope],
            ["Balance and savings scope", report.SavingsScope],
            ["Period grouping", report.Granularity]
        ]);

        var periods = report.Charts.IncomeVsExpenses
            .Select((period, index) => new[]
            {
                FormatPdfDate(period.StartDate),
                FormatPdfDate(period.EndDate),
                FormatPdfMoney(period.Income),
                FormatPdfMoney(period.Expense),
                FormatPdfMoney(report.Charts.RunningBalance[index].Balance)
            });
        yield return new PdfSection(
            "Financial overview",
            ["Period start", "Period end", "Income", "Expenses", "Running balance"],
            periods);

        var categoryRows = report.Charts.ExpensesByCategory
            .Select(category => new[]
            {
                category.Name,
                FormatPdfMoney(category.Expense),
                FormatPercentage(category.Percentage)
            })
            .ToList();
        if (categoryRows.Count == 0)
            categoryRows.Add(["No expense data", "-", "-"]);
        yield return new PdfSection("Expenses by category", ["Category", "Amount", "Share"], categoryRows);

        var insights = report.ActivityInsights;
        var top = insights.TopSpendingCategory;
        yield return new PdfSection("Activity insights", ["Insight", "Value"],
        [
            ["Top spending category", top?.Name ?? "None"],
            ["Top spending amount", FormatPdfMoney(top?.Expense ?? 0m)],
            ["Top spending share", FormatPercentage(top?.Percentage ?? 0m)],
            ["Completed saving goals", FormatCount(insights.CompletedSavingGoals)],
            ["Active saving goals", FormatCount(insights.ActiveSavingGoals)],
            ["Budgets on track", FormatCount(insights.BudgetsOnTrack)],
            ["Transactions", FormatCount(insights.TransactionCount)],
            ["Categories", FormatCount(insights.CategoryCount)]
        ]);
    }

    private static string FormatDate(DateOnly date) => date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
    private static string FormatPdfDate(DateOnly date) =>
        date.ToString("dd MMM yyyy", CultureInfo.InvariantCulture);
    private static string FormatPdfMoney(decimal amount) =>
        amount.ToString("N2", CultureInfo.InvariantCulture);
    private static string FormatMoney(decimal amount) => amount.ToString("N2", CultureInfo.InvariantCulture);
    private static string FormatPercentage(decimal value) =>
        value.ToString("N2", CultureInfo.InvariantCulture) + "%";
    private static string FormatCount(int value) => value.ToString(CultureInfo.InvariantCulture);
    private static string SvgNumber(double value) => value.ToString("0.###", CultureInfo.InvariantCulture);

    private sealed record PdfSection(
        string Title,
        string[] Headings,
        IEnumerable<string[]> Rows);
}
