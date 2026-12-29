using BidHub.Catalog.Domain;
using BidHub.Catalog.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace BidHub.Catalog.Application;

internal sealed class DecisionDelivery(
    CatalogDbContext db,
    LotStore lots,
    IOptions<CatalogModuleOptions> options,
    TimeProvider timeProvider,
    ILogger<DecisionDelivery> logger)
{
    private readonly DecisionDeliveryOptions _options = options.Value.DecisionDelivery;

    public async Task TryDeliverAsync(ModerationDecision decision, CancellationToken cancellationToken)
    {
        try
        {
            await ApplyAsync(decision, cancellationToken);
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
        {
            logger.LogWarning(
                exception,
                "Decision {DecisionId} on lot {LotId} is saved, Worker will apply it to the lot",
                decision.Id,
                decision.LotId);
        }
    }

    public async Task<bool> DeliverNextAsync(CancellationToken cancellationToken)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        var decisions = await db.Decisions
            .FromSql($"""
                SELECT d.*
                FROM catalog.moderation_decisions AS d
                WHERE d.applied_at IS NULL AND d.failed_at IS NULL AND d.next_attempt_at <= {timeProvider.GetUtcNow()}
                ORDER BY d.next_attempt_at
                LIMIT 1
                FOR UPDATE SKIP LOCKED
                """)
            .ToListAsync(cancellationToken);

        if (decisions.SingleOrDefault() is not { } decision)
        {
            return false;
        }

        try
        {
            await ApplyAsync(decision, cancellationToken);
        }
        catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
        {
            decision.Postpone(timeProvider.GetUtcNow(), _options.RetryDelay, _options.MaximumRetryDelay);
            logger.LogError(
                exception,
                "Decision {DecisionId} was not applied to lot {LotId}, attempt {Attempt}, next attempt at {NextAttemptAt}",
                decision.Id,
                decision.LotId,
                decision.Attempts,
                decision.NextAttemptAt);
        }

        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        return true;
    }

    private async Task ApplyAsync(ModerationDecision decision, CancellationToken cancellationToken)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(_options.Timeout);

        var result = await lots.ApplyDecisionAsync(decision, timeout.Token);

        if (result == DecisionDeliveryResult.LotMissing && decision.Outcome == DecisionOutcome.Approved)
        {
            decision.MarkFailed(timeProvider.GetUtcNow());
            logger.LogError(
                "Approved lot {LotId} is missing from MongoDB, decision {DecisionId} will not be retried",
                decision.LotId,
                decision.Id);

            return;
        }

        decision.MarkApplied(timeProvider.GetUtcNow());
    }
}
