namespace backend.Services;

public sealed class TokenLifetimeOptions
{
    public int AccessTokenValidityInMinutes { get; set; } = 30;
    public int TwoFactorEnrollmentTokenValidityInMinutes { get; set; } = 10;
    public int RefreshTokenValidityInDays { get; set; } = 7;
}
