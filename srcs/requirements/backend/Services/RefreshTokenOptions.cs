namespace backend.Services;

public sealed class RefreshTokenOptions
{
    public int RefreshTokenValidityInDays { get; set; } = 7;
}
