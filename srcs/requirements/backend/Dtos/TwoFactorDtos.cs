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
}

public sealed class TwoFactorEnableDto
{
    [Required]
    [RegularExpression("^[0-9]{6}$")]
    public required string TwoFactorCode { get; init; }
}


public sealed record TwoFactorSetupResponse(string SharedKey);
public sealed record TwoFactorEnableResponse( string[] RecoveryCodes, AuthResponseDto Session);
public sealed record TwoFactorRequiredResponse(bool RequiresTwoFactor);
public sealed record TwoFactorSetupRequiredResponse( bool RequiresTwoFactorSetup, string EnrollmentToken, string Email);