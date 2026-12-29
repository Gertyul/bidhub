using BidHub.Identity.Application;
using BidHub.Identity.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace BidHub.Identity.Infrastructure;

internal sealed class DemoAccountSeeder(
    IdentityDbContext db,
    IPasswordHasher passwordHasher,
    IOptions<IdentityModuleOptions> options,
    TimeProvider timeProvider)
{
    public async Task SeedAsync(CancellationToken cancellationToken)
    {
        foreach (var account in options.Value.DemoAccounts)
        {
            var email = User.NormalizeEmail(account.Email);

            if (await db.Users.AnyAsync(user => user.Email == email, cancellationToken))
            {
                continue;
            }

            var now = timeProvider.GetUtcNow();
            db.Users.Add(new User(
                Guid.CreateVersion7(now),
                email,
                account.DisplayName,
                passwordHasher.Hash(account.Password),
                account.Role == Role.Seller ? [Role.Buyer, Role.Seller] : [account.Role],
                now));
        }

        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task<Guid?> FindAsync(string role, CancellationToken cancellationToken)
    {
        if (options.Value.DemoAccounts.FirstOrDefault(account => account.Role == role) is not { } account)
        {
            return null;
        }

        var email = User.NormalizeEmail(account.Email);

        return await db.Users
            .Where(user => user.Email == email)
            .Select(user => (Guid?)user.Id)
            .SingleOrDefaultAsync(cancellationToken);
    }
}
