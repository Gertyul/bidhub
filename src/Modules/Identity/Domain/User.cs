namespace BidHub.Identity.Domain;

internal sealed class User(
    Guid id,
    string email,
    string displayName,
    string passwordHash,
    string[] roles,
    DateTimeOffset createdAt)
{
    public Guid Id { get; private set; } = id;

    public string Email { get; private set; } = email;

    public string DisplayName { get; private set; } = displayName;

    public string PasswordHash { get; private set; } = passwordHash;

    public string[] Roles { get; private set; } = roles;

    public DateTimeOffset CreatedAt { get; private set; } = createdAt;

    public static string NormalizeEmail(string email) => email.ToLowerInvariant();

    public static User Create(
        string email,
        string displayName,
        string passwordHash,
        string role,
        DateTimeOffset now) =>
        new(Guid.CreateVersion7(now), NormalizeEmail(email), displayName.Trim(), passwordHash, [role], now);
}
