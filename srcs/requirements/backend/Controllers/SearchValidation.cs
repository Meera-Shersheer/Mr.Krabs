namespace backend.Controllers;

internal static class SearchValidation
{
    internal const decimal MaxAmount = 9999999999999999.99m;

    internal static bool IsValidPage(int page, int pageSize) =>
        page is >= 1 and <= 10_000 && pageSize is >= 1 and <= 100;

    internal static int TotalPages(int total, int pageSize) =>
        (int)((total + (long)pageSize - 1) / pageSize);

    internal static string? ValidateDateRange(DateOnly? from, DateOnly? to, bool required = false)
    {
        if (from.HasValue != to.HasValue || (required && !from.HasValue))
            return "Choose both a start and an end date.";

        if (from is { } start && to is { } end && start > end)
            return "The start date must be on or before the end date.";

        return null;
    }

    internal static bool IsValidRange(decimal? min, decimal? max,
        decimal lowest = 0m, decimal highest = MaxAmount)
    {
        return !(min > max) &&
            IsValidBound(min, lowest, highest) &&
            IsValidBound(max, lowest, highest);
    }

    private static bool IsValidBound(decimal? bound, decimal lowest, decimal highest)
    {
        return bound is not decimal value ||
            (value >= lowest && value <= highest && decimal.Round(value, 2) == value);
    }
}
