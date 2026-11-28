namespace backend.Privacy;

internal enum PrivacyOutcome
{
    Success,
    Invalid,
    NotFound,
    Conflict,
    Unavailable
}

internal sealed record PrivacyResult(PrivacyOutcome Outcome, object? Value)
{
    public static PrivacyResult Success(object value) => new(PrivacyOutcome.Success, value);
    public static PrivacyResult Invalid(string message) => new(PrivacyOutcome.Invalid, message);
    public static PrivacyResult NotFound(string message) => new(PrivacyOutcome.NotFound, message);
    public static PrivacyResult Conflict(string message) => new(PrivacyOutcome.Conflict, message);
    public static PrivacyResult Unavailable(string message) => new(PrivacyOutcome.Unavailable, message);
}
