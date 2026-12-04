using System.ComponentModel.DataAnnotations;

namespace backend.Dtos;

public abstract class TwoFactorProofDto : IValidatableObject
{
    [RegularExpression("^[0-9]{6}$")]
    public string? TwoFactorCode { get; init; }

    [StringLength(32, MinimumLength = 1)]
    public string? RecoveryCode { get; init; }

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (TwoFactorCode != null && RecoveryCode != null)
        {
            yield return new ValidationResult("Supply either an authenticator code or a recovery code.",
                [nameof(TwoFactorCode), nameof(RecoveryCode)]);
        }
    }
}

public class TwoFactorSetupDto
{
    [Required]
    public required string Password { get; init; }
}

public sealed class TwoFactorEnableDto : TwoFactorSetupDto
{
    [Required]
    [RegularExpression("^[0-9]{6}$")]
    public required string TwoFactorCode { get; init; }
}

public sealed class TwoFactorDisableDto : TwoFactorProofDto
{
    [Required]
    public required string Password { get; init; }
}

public sealed record TwoFactorSetupResponse(string SharedKey);
public sealed record TwoFactorEnableResponse(string[] RecoveryCodes);
public sealed record TwoFactorRequiredResponse(bool RequiresTwoFactor);
