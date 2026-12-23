using System.Text.RegularExpressions;
using FluentValidation;

namespace BidHub.Identity.Application;

internal sealed class RegisterRequestValidator : AbstractValidator<RegisterRequest>
{
    public RegisterRequestValidator()
    {
        RuleFor(x => x.Email).ValidEmail();
        RuleFor(x => x.Password)
            .Cascade(CascadeMode.Stop)
            .NotEmpty()
            .Length(CredentialRules.MinimumPasswordLength, CredentialRules.MaximumPasswordLength);
        RuleFor(x => x.DisplayName)
            .Cascade(CascadeMode.Stop)
            .NotEmpty()
            .Must(name => name.Trim().Length is >= 2 and <= 50)
            .WithMessage("'Display Name' must be between 2 and 50 characters.")
            .Must(name => !name.Any(char.IsControl))
            .WithMessage("'Display Name' must not contain control characters.");
    }
}

internal sealed class LoginRequestValidator : AbstractValidator<LoginRequest>
{
    public LoginRequestValidator()
    {
        RuleFor(x => x.Email).ValidEmail();
        RuleFor(x => x.Password)
            .Cascade(CascadeMode.Stop)
            .NotEmpty()
            .MaximumLength(CredentialRules.MaximumPasswordLength);
    }
}

internal static partial class CredentialRules
{
    public const int MinimumPasswordLength = 12;
    public const int MaximumPasswordLength = 128;
    private const int MaximumEmailLength = 254;

    public static IRuleBuilderOptions<T, string> ValidEmail<T>(this IRuleBuilderInitial<T, string> rule) =>
        rule.Cascade(CascadeMode.Stop)
            .NotEmpty()
            .MaximumLength(MaximumEmailLength)
            .Must(email => EmailPattern().IsMatch(email))
            .WithMessage("'Email' is not a valid email address.");

    [GeneratedRegex(@"\A[^\s@\p{C}]+@[^\s@\p{C}]+\.[^\s@\p{C}]+\z", RegexOptions.NonBacktracking)]
    private static partial Regex EmailPattern();
}
