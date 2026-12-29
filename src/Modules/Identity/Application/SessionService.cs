using BidHub.Identity.Domain;
using BidHub.Identity.Infrastructure;
using BidHub.Web;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace BidHub.Identity.Application;

internal sealed record SessionTokens(
    AccessToken AccessToken,
    string RefreshToken,
    DateTimeOffset RefreshTokenExpiresAt);

internal sealed class SessionService(
    IdentityDbContext db,
    PasswordHashingGate passwordHashing,
    IAccessTokenIssuer accessTokenIssuer,
    IOptions<IdentityModuleOptions> options,
    TimeProvider timeProvider)
{
    public async Task<ApiResult<SessionTokens>> LoginAsync(LoginRequest request, CancellationToken cancellationToken)
    {
        var email = User.NormalizeEmail(request.Email);
        var user = await db.Users.SingleOrDefaultAsync(x => x.Email == email, cancellationToken);
        var passwordMatches = await passwordHashing.TryVerifyAsync(
            request.Password,
            user?.PasswordHash,
            cancellationToken);

        if (passwordMatches is null)
        {
            return AuthError.ServerBusy;
        }

        if (user is null || passwordMatches is false)
        {
            return AuthError.InvalidCredentials;
        }

        var now = timeProvider.GetUtcNow();
        var session = Session.Start(user.Id, now);
        db.Sessions.Add(session);
        var (_, tokens) = IssueTokens(user, session, now);
        await db.SaveChangesAsync(cancellationToken);

        return tokens;
    }

    public async Task<ApiResult<SessionTokens>> RefreshAsync(string secret, CancellationToken cancellationToken)
    {
        var tokenHash = RefreshTokenSecret.Hash(secret);
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);

        if (await LockSessionAsync(tokenHash, cancellationToken) is not { } session)
        {
            return AuthError.InvalidRefreshToken;
        }

        var token = await db.RefreshTokens.SingleAsync(x => x.TokenHash == tokenHash, cancellationToken);
        var now = timeProvider.GetUtcNow();

        if (!session.IsActive(now))
        {
            return AuthError.InvalidRefreshToken;
        }

        if (token.UsedAt is not null)
        {
            if (await IsConcurrentRefreshAsync(token, now, cancellationToken))
            {
                return AuthError.RefreshAlreadyRotated;
            }

            session.Revoke(now);
            await db.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);

            return AuthError.InvalidRefreshToken;
        }

        if (token.IsExpired(now))
        {
            return AuthError.InvalidRefreshToken;
        }

        var user = await db.Users.SingleAsync(x => x.Id == session.UserId, cancellationToken);
        var (successor, tokens) = IssueTokens(user, session, now);
        token.ReplaceWith(successor, now);
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        return tokens;
    }

    public Task LogoutAsync(string secret, CancellationToken cancellationToken)
    {
        var tokenHash = RefreshTokenSecret.Hash(secret);
        DateTimeOffset? now = timeProvider.GetUtcNow();

        return db.Sessions
            .Where(session => session.RevokedAt == null)
            .Where(session => db.RefreshTokens.Any(token =>
                token.TokenHash == tokenHash && token.SessionId == session.Id))
            .ExecuteUpdateAsync(
                update => update.SetProperty(session => session.RevokedAt, now),
                cancellationToken);
    }

    private async Task<Session?> LockSessionAsync(byte[] tokenHash, CancellationToken cancellationToken)
    {
        var sessions = await db.Sessions
            .FromSql($"""
                SELECT s.*
                FROM identity.sessions AS s
                WHERE s.id = (SELECT t.session_id FROM identity.refresh_tokens AS t WHERE t.token_hash = {tokenHash})
                FOR UPDATE
                """)
            .ToListAsync(cancellationToken);

        return sessions.SingleOrDefault();
    }

    private async Task<bool> IsConcurrentRefreshAsync(
        RefreshToken token,
        DateTimeOffset now,
        CancellationToken cancellationToken) =>
        token.WasUsedWithin(options.Value.RefreshReuseWindow, now)
        && await db.RefreshTokens.AnyAsync(
            successor => successor.Id == token.ReplacedById && successor.UsedAt == null,
            cancellationToken);

    private (RefreshToken Token, SessionTokens Tokens) IssueTokens(User user, Session session, DateTimeOffset now)
    {
        var secret = RefreshTokenSecret.Generate();
        var token = RefreshToken.Issue(session, RefreshTokenSecret.Hash(secret), now);
        db.RefreshTokens.Add(token);

        return (token, new SessionTokens(accessTokenIssuer.Issue(user, session.Id, now), secret, token.ExpiresAt));
    }
}
