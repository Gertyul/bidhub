using BidHub.Catalog.Domain;
using Microsoft.EntityFrameworkCore;

namespace BidHub.Catalog.Infrastructure;

internal sealed class CatalogDbContext(DbContextOptions<CatalogDbContext> options) : DbContext(options)
{
    public const string Schema = "catalog";
    public const string MigrationsHistoryTable = "__ef_migrations_history";
    public const string LotNumbers = "lot_numbers";
    public const string UniqueSubmissionIndex = "ux_moderation_decisions_lot_id_submission";

    public DbSet<ModerationDecision> Decisions => Set<ModerationDecision>();

    public DbSet<AuditEntry> AuditLog => Set<AuditEntry>();

    public DbSet<OutboxMessage> Outbox => Set<OutboxMessage>();

    public Task<int> TakeLotNumberAsync(CancellationToken cancellationToken) =>
        Database.SqlQuery<int>($"SELECT nextval('catalog.lot_numbers')::int AS \"Value\"").SingleAsync(cancellationToken);

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema(Schema);
        modelBuilder.HasSequence<int>(LotNumbers);

        modelBuilder.Entity<ModerationDecision>(decision =>
        {
            decision.ToTable("moderation_decisions", table =>
            {
                table.HasCheckConstraint(
                    "ck_moderation_decisions_return_reason",
                    "outcome <> 'Returned' OR reason IS NOT NULL");
                table.HasCheckConstraint(
                    "ck_moderation_decisions_lot_number",
                    "outcome <> 'Approved' OR lot_number IS NOT NULL");
            });
            decision.HasKey(x => x.Id).HasName("pk_moderation_decisions");
            decision.HasIndex(x => new { x.LotId, x.Submission }).IsUnique().HasDatabaseName(UniqueSubmissionIndex);
            decision.HasIndex(x => x.LotNumber).IsUnique().HasDatabaseName("ux_moderation_decisions_lot_number");
            decision.HasIndex(x => x.NextAttemptAt)
                .HasFilter("applied_at IS NULL AND failed_at IS NULL")
                .HasDatabaseName("ix_moderation_decisions_pending");
            decision.Property(x => x.Id).HasColumnName("id").ValueGeneratedNever();
            decision.Property(x => x.LotId).HasColumnName("lot_id");
            decision.Property(x => x.Submission).HasColumnName("submission");
            decision.Property(x => x.LotNumber).HasColumnName("lot_number")
                .HasDefaultValueSql("nextval('catalog.lot_numbers')").ValueGeneratedNever();
            decision.Property(x => x.SellerId).HasColumnName("seller_id");
            decision.Property(x => x.ModeratorId).HasColumnName("moderator_id");
            decision.Property(x => x.Outcome).HasColumnName("outcome").HasConversion<string>();
            decision.Property(x => x.Reason).HasColumnName("reason");
            decision.Property(x => x.StartPriceCents).HasColumnName("start_price_cents");
            decision.Property(x => x.StartsAt).HasColumnName("starts_at");
            decision.Property(x => x.EndsAt).HasColumnName("ends_at");
            decision.Property(x => x.DecidedAt).HasColumnName("decided_at");
            decision.Property(x => x.AppliedAt).HasColumnName("applied_at");
            decision.Property(x => x.FailedAt).HasColumnName("failed_at");
            decision.Property(x => x.Attempts).HasColumnName("attempts");
            decision.Property(x => x.NextAttemptAt).HasColumnName("next_attempt_at");
            decision.Ignore(x => x.LotStatus);
        });

        modelBuilder.Entity<AuditEntry>(entry =>
        {
            entry.ToTable("audit_log");
            entry.HasKey(x => x.Id).HasName("pk_audit_log");
            entry.HasIndex(x => x.SubjectId).HasDatabaseName("ix_audit_log_subject_id");
            entry.Property(x => x.Id).HasColumnName("id").ValueGeneratedNever();
            entry.Property(x => x.ActorId).HasColumnName("actor_id");
            entry.Property(x => x.Action).HasColumnName("action");
            entry.Property(x => x.SubjectId).HasColumnName("subject_id");
            entry.Property(x => x.Details).HasColumnName("details").HasColumnType("jsonb");
            entry.Property(x => x.OccurredAt).HasColumnName("occurred_at");
        });

        modelBuilder.Entity<OutboxMessage>(message =>
        {
            message.ToTable("outbox");
            message.HasKey(x => x.Id).HasName("pk_outbox");
            message.HasIndex(x => x.OccurredAt)
                .HasFilter("published_at IS NULL")
                .HasDatabaseName("ix_outbox_unpublished");
            message.Property(x => x.Id).HasColumnName("id").ValueGeneratedNever();
            message.Property(x => x.Type).HasColumnName("type");
            message.Property(x => x.Payload).HasColumnName("payload").HasColumnType("jsonb");
            message.Property(x => x.OccurredAt).HasColumnName("occurred_at");
            message.Property(x => x.PublishedAt).HasColumnName("published_at");
        });
    }
}
