namespace backend.Dtos;

public sealed class GoogleLoginDto : TwoFactorProofDto
{
    public string? Password { get; init; }
}

public sealed record GoogleLinkRequiredResponse(bool RequiresAccountLink);
