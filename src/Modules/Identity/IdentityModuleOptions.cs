using System.Text;
using BidHub.Web.RateLimiting;
using Microsoft.Extensions.Options;

namespace BidHub.Identity;

internal sealed class IdentityModuleOptions
{
    public const string SectionName = "Identity";
    public const int MinimumKeyBytes = 32;

    public string SigningKey { get; init; } = string.Empty;

    public string DeviceKey { get; init; } = string.Empty;

    public TimeSpan RefreshReuseWindow { get; init; } = TimeSpan.FromSeconds(10);

    public IdentityRateLimits RateLimits { get; init; } = new();

    public PasswordHashingOptions PasswordHashing { get; init; } = new();

    public DemoAccountOptions[] DemoAccounts { get; init; } = [];
}

internal sealed class IdentityRateLimits
{
    public RateLimitRule RegistrationPerClientIp { get; init; } = new(10, TimeSpan.FromHours(1));

    public RateLimitRule LoginPerClientIp { get; init; } = new(20, TimeSpan.FromMinutes(5));

    public RateLimitRule LoginPerClientIpAndAccount { get; init; } = new(5, TimeSpan.FromMinutes(15));

    public RateLimitRule LoginPerAccount { get; init; } = new(30, TimeSpan.FromMinutes(15));

    public RateLimitRule LoginPerDevice { get; init; } = new(10, TimeSpan.FromMinutes(15));
}

internal sealed class PasswordHashingOptions
{
    public int MaxConcurrency { get; init; } = 4;

    public int QueueLimit { get; init; } = 32;
}

internal sealed class DemoAccountOptions
{
    public required string Email { get; init; }

    public required string Password { get; init; }

    public required string DisplayName { get; init; }

    public required string Role { get; init; }
}

internal sealed class IdentityModuleOptionsValidator : IValidateOptions<IdentityModuleOptions>
{
    public ValidateOptionsResult Validate(string? name, IdentityModuleOptions options)
    {
        var failures = GetFailures(options).ToArray();

        return failures.Length == 0 ? ValidateOptionsResult.Success : ValidateOptionsResult.Fail(failures);
    }

    private static IEnumerable<string> GetFailures(IdentityModuleOptions options)
    {
        if (!IsLongEnough(options.SigningKey))
        {
            yield return $"Identity:SigningKey must be set and contain at least {IdentityModuleOptions.MinimumKeyBytes} bytes.";
        }

        if (!IsLongEnough(options.DeviceKey))
        {
            yield return $"Identity:DeviceKey must be set and contain at least {IdentityModuleOptions.MinimumKeyBytes} bytes.";
        }
        else if (options.DeviceKey == options.SigningKey)
        {
            yield return "Identity:DeviceKey must differ from Identity:SigningKey.";
        }

        if (options.RefreshReuseWindow < TimeSpan.Zero)
        {
            yield return "Identity:RefreshReuseWindow must not be negative.";
        }

        if (options.PasswordHashing.MaxConcurrency <= 0)
        {
            yield return "Identity:PasswordHashing:MaxConcurrency must be positive.";
        }

        if (options.PasswordHashing.QueueLimit < 0)
        {
            yield return "Identity:PasswordHashing:QueueLimit must not be negative.";
        }

        foreach (var failure in GetFailures(options.RateLimits))
        {
            yield return failure;
        }
    }

    private static IEnumerable<string> GetFailures(IdentityRateLimits limits)
    {
        (string Name, RateLimitRule Rule)[] rules =
        [
            (nameof(limits.RegistrationPerClientIp), limits.RegistrationPerClientIp),
            (nameof(limits.LoginPerClientIp), limits.LoginPerClientIp),
            (nameof(limits.LoginPerClientIpAndAccount), limits.LoginPerClientIpAndAccount),
            (nameof(limits.LoginPerAccount), limits.LoginPerAccount),
            (nameof(limits.LoginPerDevice), limits.LoginPerDevice),
        ];

        foreach (var (name, _) in rules.Where(rule => !rule.Rule.IsValid))
        {
            yield return $"Identity:RateLimits:{name} must have a positive limit and a period of at most one day.";
        }

        if (rules.All(rule => rule.Rule.IsValid)
            && !limits.LoginPerAccount.IsLooserThan(limits.LoginPerClientIpAndAccount))
        {
            yield return "Identity:RateLimits:LoginPerAccount must be looser than LoginPerClientIpAndAccount, otherwise one client could block an account.";
        }
    }

    private static bool IsLongEnough(string key) => Encoding.UTF8.GetByteCount(key) >= IdentityModuleOptions.MinimumKeyBytes;
}
