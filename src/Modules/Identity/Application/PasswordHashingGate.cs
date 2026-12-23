using System.Threading.RateLimiting;
using Microsoft.Extensions.Options;

namespace BidHub.Identity.Application;

internal sealed class PasswordHashingGate(IPasswordHasher hasher, IOptions<IdentityModuleOptions> options) : IDisposable
{
    private readonly ConcurrencyLimiter _limiter = new(new ConcurrencyLimiterOptions
    {
        PermitLimit = options.Value.PasswordHashing.MaxConcurrency,
        QueueLimit = options.Value.PasswordHashing.QueueLimit,
        QueueProcessingOrder = QueueProcessingOrder.OldestFirst,
    });

    public async Task<string?> TryHashAsync(string password, CancellationToken cancellationToken)
    {
        using var lease = await _limiter.AcquireAsync(1, cancellationToken);

        return lease.IsAcquired ? hasher.Hash(password) : null;
    }

    public async Task<bool?> TryVerifyAsync(string password, string? passwordHash, CancellationToken cancellationToken)
    {
        using var lease = await _limiter.AcquireAsync(1, cancellationToken);

        return lease.IsAcquired ? hasher.Verify(password, passwordHash ?? hasher.DecoyHash) : null;
    }

    public void Dispose() => _limiter.Dispose();
}
