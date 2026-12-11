namespace backend.Privacy;

internal enum PrivacyOutcome
{
    Success,
    NotFound,
    Conflict,
    Forbidden
}

internal sealed record PrivacyResult(PrivacyOutcome Outcome, object? Value)
{
    public static PrivacyResult Success(object value) => new(PrivacyOutcome.Success, value);
    public static PrivacyResult NotFound(string message) => new(PrivacyOutcome.NotFound, message);
    public static PrivacyResult Conflict(string message) => new(PrivacyOutcome.Conflict, message);
    public static PrivacyResult Forbidden(string message) => new(PrivacyOutcome.Forbidden, message);
}
