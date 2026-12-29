using System.Text.Json;
using BidHub.Catalog.Domain;
using BidHub.Catalog.Infrastructure;
using BidHub.Contracts;
using BidHub.Web;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Npgsql;

namespace BidHub.Catalog.Application;

internal sealed class ModerationService(
    LotStore lots,
    CatalogDbContext db,
    DecisionDelivery delivery,
    IOptions<CatalogModuleOptions> options,
    TimeProvider timeProvider)
{
    public async Task<ApiResult<LotUnderReview>> FindAsync(Guid lotId, CancellationToken cancellationToken) =>
        await lots.FindAsync(lotId, cancellationToken) is { Status: LotStatus.InReview } lot
            ? LotUnderReview.From(lot)
            : CatalogError.LotNotFound;

    public Task<ApiResult<DecisionResponse>> ApproveAsync(
        Guid lotId,
        Guid moderatorId,
        int submission,
        CancellationToken cancellationToken) =>
        DecideAsync(lotId, moderatorId, submission, DecisionOutcome.Approved, null, cancellationToken);

    public Task<ApiResult<DecisionResponse>> ReturnAsync(
        Guid lotId,
        Guid moderatorId,
        int submission,
        string reason,
        CancellationToken cancellationToken) =>
        DecideAsync(lotId, moderatorId, submission, DecisionOutcome.Returned, reason.Trim(), cancellationToken);

    private async Task<ApiResult<DecisionResponse>> DecideAsync(
        Guid lotId,
        Guid moderatorId,
        int submission,
        DecisionOutcome outcome,
        string? reason,
        CancellationToken cancellationToken)
    {
        if (await lots.FindAsync(lotId, cancellationToken) is not { WasSubmitted: true } lot)
        {
            return CatalogError.LotNotFound;
        }

        if (lot.SellerId == moderatorId)
        {
            return CatalogError.OwnLot;
        }

        if (!lot.AwaitsDecision(submission))
        {
            return CatalogError.LotAlreadyDecided;
        }

        var now = timeProvider.GetUtcNow();

        if (outcome == DecisionOutcome.Approved && lot.StartsAt <= now)
        {
            return CatalogError.StartTimePassed;
        }

        int? number = outcome == DecisionOutcome.Approved ? await db.TakeLotNumberAsync(cancellationToken) : null;
        var decision = CreateDecision(lot, number, moderatorId, outcome, reason, now);
        db.Decisions.Add(decision);
        db.AuditLog.Add(CreateAuditEntry(decision));

        if (outcome == DecisionOutcome.Approved)
        {
            db.Outbox.Add(CreateMessage(decision, number!.Value, lot.Title));
        }

        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException exception) when (IsAlreadyDecided(exception))
        {
            return CatalogError.LotAlreadyDecided;
        }

        await delivery.TryDeliverAsync(decision, CancellationToken.None);

        return DecisionResponse.From(decision);
    }

    private static AuditEntry CreateAuditEntry(ModerationDecision decision) => new()
    {
        Id = Guid.CreateVersion7(decision.DecidedAt),
        ActorId = decision.ModeratorId,
        Action = decision.Outcome == DecisionOutcome.Approved ? "lot.approved" : "lot.returned",
        SubjectId = decision.LotId,
        Details = JsonSerializer.Serialize(
            new { decision.Submission, decision.LotNumber, decision.Reason },
            JsonSerializerOptions.Web),
        OccurredAt = decision.DecidedAt,
    };

    private static OutboxMessage CreateMessage(ModerationDecision decision, int lotNumber, string title) => new()
    {
        Id = decision.Id,
        Type = nameof(LotApproved),
        Payload = JsonSerializer.Serialize(
            new LotApproved(
                decision.Id,
                decision.LotId,
                lotNumber,
                decision.SellerId,
                title,
                decision.StartPriceCents,
                decision.StartsAt,
                decision.EndsAt,
                decision.DecidedAt),
            JsonSerializerOptions.Web),
        OccurredAt = decision.DecidedAt,
    };

    private static bool IsAlreadyDecided(DbUpdateException exception) =>
        exception.InnerException is PostgresException
        {
            SqlState: PostgresErrorCodes.UniqueViolation,
            ConstraintName: CatalogDbContext.UniqueSubmissionIndex,
        };

    private ModerationDecision CreateDecision(
        Lot lot,
        int? number,
        Guid moderatorId,
        DecisionOutcome outcome,
        string? reason,
        DateTimeOffset now) => new()
        {
            Id = Guid.CreateVersion7(now),
            LotId = lot.Id,
            Submission = lot.Submission,
            LotNumber = number,
            SellerId = lot.SellerId,
            ModeratorId = moderatorId,
            Outcome = outcome,
            Reason = reason,
            StartPriceCents = lot.StartPriceCents!.Value,
            StartsAt = lot.StartsAt!.Value,
            EndsAt = lot.EndsAt!.Value,
            DecidedAt = now,
            NextAttemptAt = now + options.Value.DecisionDelivery.RetryDelay,
        };
}
