using BidHub.Identity.Domain;
using BidHub.Identity.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace BidHub.Identity.Application;

internal sealed record UserProfile(Guid Id, string Email, string DisplayName, string[] Roles);

internal sealed class AccountService(IdentityDbContext db, IPasswordHasher passwordHasher, TimeProvider timeProvider)
{
    public async Task<AuthResult<UserProfile>> RegisterAsync(
        RegisterRequest request,
        CancellationToken cancellationToken)
    {
        var user = User.Create(
            request.Email,
            request.DisplayName,
            passwordHasher.Hash(request.Password),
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

    private static bool IsDuplicateEmail(DbUpdateException exception) =>
        exception.InnerException is PostgresException
        {
            SqlState: PostgresErrorCodes.UniqueViolation,
            ConstraintName: IdentityDbContext.UniqueEmailIndex,
        };
}
