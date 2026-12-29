using BidHub.Catalog.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace BidHub.IntegrationTests.Catalog;

internal sealed class SaveInterceptor : SaveChangesInterceptor
{
    private int _committed;

    public Func<Task>? BeforeDecision { get; init; }

    public Func<Task>? AfterDecision { get; init; }

    public override async ValueTask<InterceptionResult<int>> SavingChangesAsync(
        DbContextEventData eventData,
        InterceptionResult<int> result,
        CancellationToken cancellationToken = default)
    {
        var isDecision = eventData.Context!.ChangeTracker
            .Entries<ModerationDecision>()
            .Any(entry => entry.State == EntityState.Added);

        if (isDecision && BeforeDecision is not null)
        {
            await BeforeDecision();
        }

        return result;
    }

    public override async ValueTask<int> SavedChangesAsync(
        SaveChangesCompletedEventData eventData,
        int result,
        CancellationToken cancellationToken = default)
    {
        if (AfterDecision is not null && Interlocked.Exchange(ref _committed, 1) == 0)
        {
            await AfterDecision();
        }

        return result;
    }
}
