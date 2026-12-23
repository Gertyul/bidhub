namespace BidHub.Identity.Domain;

internal sealed class Session(Guid id, Guid userId, DateTimeOffset createdAt, DateTimeOffset expiresAt)
{
    public static readonly TimeSpan Lifetime = TimeSpan.FromDays(30);

    public Guid Id { get; private set; } = id;

    public Guid UserId { get; private set; } = userId;

    public DateTimeOffset CreatedAt { get; private set; } = createdAt;

    public DateTimeOffset ExpiresAt { get; private set; } = expiresAt;

    public DateTimeOffset? RevokedAt { get; private set; }

    public static Session Start(Guid userId, DateTimeOffset now) =>
        new(Guid.CreateVersion7(now), userId, now, now + Lifetime);

    public bool IsActive(DateTimeOffset now) => RevokedAt is null && now < ExpiresAt;

    public void Revoke(DateTimeOffset now) => RevokedAt ??= now;
}
