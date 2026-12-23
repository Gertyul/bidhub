namespace BidHub.Identity;

internal sealed class IdentityModuleOptions
{
    public const string SectionName = "Identity";
    public const int MinimumSigningKeyBytes = 32;

    public string SigningKey { get; init; } = string.Empty;

    public TimeSpan RefreshReuseWindow { get; init; } = TimeSpan.FromSeconds(10);

    public string[] AllowedOrigins { get; init; } = [];

    public DemoAccountOptions[] DemoAccounts { get; init; } = [];
}

internal sealed class DemoAccountOptions
{
    public required string Email { get; init; }

    public required string Password { get; init; }

    public required string DisplayName { get; init; }

    public required string Role { get; init; }
}
