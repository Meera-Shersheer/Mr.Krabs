namespace backend.Dtos;

public sealed record AdminDashboardSpendingDto(
    decimal TotalExpenses,
    decimal OthersThresholdPercent,
    IReadOnlyList<AdminSpendingCategoryDto> Categories,
    AdminSpendingOthersDto? Others);

public sealed record AdminSpendingCategoryDto(string Name, decimal Amount, decimal Percentage);

public sealed record AdminSpendingOthersDto(
    decimal Amount,
    decimal Percentage,
    IReadOnlyList<AdminSpendingCategoryDto> Breakdown);
