using BidHub.Identity.Domain;
using BidHub.Identity.Infrastructure;
using BidHub.Web;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace BidHub.Identity.Application;

internal sealed record UserProfile(Guid Id, string Email, string DisplayName, string[] Roles);

internal sealed class AccountService(IdentityDbContext db, PasswordHashingGate passwordHashing, TimeProvider timeProvider)
{
    public async Task<ApiResult<UserProfile>> RegisterAsync(
        RegisterRequest request,
        CancellationToken cancellationToken)
    {
        if (await passwordHashing.TryHashAsync(request.Password, cancellationToken) is not { } passwordHash)
        {
            return AuthError.ServerBusy;
        }

        var user = User.Create(
            request.Email,
            request.DisplayName,
            passwordHash,
            Role.Buyer,
            timeProvider.GetUtcNow());
        db.Users.Add(user);

        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException exception) when (IsDuplicateEmail(exception))
        {
            return AuthError.EmailTaken;
        }

        return new UserProfile(user.Id, user.Email, user.DisplayName, user.Roles);
    }

    public Task<UserProfile?> FindProfileAsync(Guid userId, CancellationToken cancellationToken) =>
        db.Users
            .Where(user => user.Id == userId)
            .Select(user => new UserProfile(user.Id, user.Email, user.DisplayName, user.Roles))
            .SingleOrDefaultAsync(cancellationToken);

    public async Task<UserProfile?> EnableSellerAsync(Guid userId, CancellationToken cancellationToken)
    {
        await db.Database.ExecuteSqlAsync(
            $"""
            UPDATE identity.users
            SET roles = array_append(roles, {Role.Seller})
            WHERE id = {userId} AND NOT ({Role.Seller} = ANY(roles))
            """,
            cancellationToken);

        return await FindProfileAsync(userId, cancellationToken);
    }

    private static bool IsDuplicateEmail(DbUpdateException exception) =>
        exception.InnerException is PostgresException
        {
            SqlState: PostgresErrorCodes.UniqueViolation,
            ConstraintName: IdentityDbContext.UniqueEmailIndex,
        };
}
