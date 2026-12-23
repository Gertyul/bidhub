namespace BidHub.Identity.Domain;

internal sealed class RefreshToken(
    Guid id,
    Guid sessionId,
    byte[] tokenHash,
    DateTimeOffset createdAt,
    DateTimeOffset expiresAt)
{
    public static readonly TimeSpan Lifetime = TimeSpan.FromDays(14);

    public Guid Id { get; private set; } = id;

    public Guid SessionId { get; private set; } = sessionId;

    public byte[] TokenHash { get; private set; } = tokenHash;

    public DateTimeOffset CreatedAt { get; private set; } = createdAt;

    public DateTimeOffset ExpiresAt { get; private set; } = expiresAt;

    public DateTimeOffset? UsedAt { get; private set; }

    public Guid? ReplacedById { get; private set; }

    public static RefreshToken Issue(Session session, byte[] tokenHash, DateTimeOffset now)
    {
        var expiresAt = now + Lifetime;

        return new RefreshToken(
            Guid.CreateVersion7(now),
            session.Id,
            tokenHash,
            now,
            expiresAt < session.ExpiresAt ? expiresAt : session.ExpiresAt);
    }

    public bool IsExpired(DateTimeOffset now) => now >= ExpiresAt;

    public bool WasUsedWithin(TimeSpan window, DateTimeOffset now) => UsedAt is { } usedAt && now - usedAt < window;

    public void ReplaceWith(RefreshToken successor, DateTimeOffset now)
    {
        UsedAt = now;
        ReplacedById = successor.Id;
    }
}
