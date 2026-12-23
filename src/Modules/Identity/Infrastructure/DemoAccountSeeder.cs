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

            db.Users.Add(User.Create(
                email,
                account.DisplayName,
                passwordHasher.Hash(account.Password),
                account.Role,
                timeProvider.GetUtcNow()));
        }

        await db.SaveChangesAsync(cancellationToken);
    }
}
