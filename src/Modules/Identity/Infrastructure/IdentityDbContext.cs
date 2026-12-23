using BidHub.Identity.Domain;
using Microsoft.EntityFrameworkCore;

namespace BidHub.Identity.Infrastructure;

internal sealed class IdentityDbContext(DbContextOptions<IdentityDbContext> options) : DbContext(options)
{
    public const string Schema = "identity";
    public const string MigrationsHistoryTable = "__ef_migrations_history";
    public const string UniqueEmailIndex = "ux_users_email";

    public DbSet<User> Users => Set<User>();

    public DbSet<Session> Sessions => Set<Session>();

    public DbSet<RefreshToken> RefreshTokens => Set<RefreshToken>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema(Schema);

        modelBuilder.Entity<User>(user =>
        {
            user.ToTable("users");
            user.HasKey(x => x.Id).HasName("pk_users");
            user.HasIndex(x => x.Email).IsUnique().HasDatabaseName(UniqueEmailIndex);
            user.Property(x => x.Id).HasColumnName("id").ValueGeneratedNever();
            user.Property(x => x.Email).HasColumnName("email");
            user.Property(x => x.DisplayName).HasColumnName("display_name");
            user.Property(x => x.PasswordHash).HasColumnName("password_hash");
            user.Property(x => x.Roles).HasColumnName("roles");
            user.Property(x => x.CreatedAt).HasColumnName("created_at");
        });

        modelBuilder.Entity<Session>(session =>
        {
            session.ToTable("sessions");
            session.HasKey(x => x.Id).HasName("pk_sessions");
            session.HasIndex(x => x.UserId).HasDatabaseName("ix_sessions_user_id");
            session.HasOne<User>().WithMany().HasForeignKey(x => x.UserId)
                .HasConstraintName("fk_sessions_user_id").OnDelete(DeleteBehavior.Cascade);
            session.Property(x => x.Id).HasColumnName("id").ValueGeneratedNever();
            session.Property(x => x.UserId).HasColumnName("user_id");
            session.Property(x => x.CreatedAt).HasColumnName("created_at");
            session.Property(x => x.ExpiresAt).HasColumnName("expires_at");
            session.Property(x => x.RevokedAt).HasColumnName("revoked_at");
        });

        modelBuilder.Entity<RefreshToken>(token =>
        {
            token.ToTable("refresh_tokens");
            token.HasKey(x => x.Id).HasName("pk_refresh_tokens");
            token.HasIndex(x => x.TokenHash).IsUnique().HasDatabaseName("ux_refresh_tokens_token_hash");
            token.HasIndex(x => x.SessionId).HasDatabaseName("ix_refresh_tokens_session_id");
            token.HasIndex(x => x.ReplacedById).IsUnique().HasDatabaseName("ux_refresh_tokens_replaced_by_id");
            token.HasOne<Session>().WithMany().HasForeignKey(x => x.SessionId)
                .HasConstraintName("fk_refresh_tokens_session_id").OnDelete(DeleteBehavior.Cascade);
            token.HasOne<RefreshToken>().WithOne().HasForeignKey<RefreshToken>(x => x.ReplacedById)
                .HasConstraintName("fk_refresh_tokens_replaced_by_id").OnDelete(DeleteBehavior.NoAction);
            token.Property(x => x.Id).HasColumnName("id").ValueGeneratedNever();
            token.Property(x => x.SessionId).HasColumnName("session_id");
            token.Property(x => x.TokenHash).HasColumnName("token_hash");
            token.Property(x => x.CreatedAt).HasColumnName("created_at");
            token.Property(x => x.ExpiresAt).HasColumnName("expires_at");
            token.Property(x => x.UsedAt).HasColumnName("used_at");
            token.Property(x => x.ReplacedById).HasColumnName("replaced_by_id");
        });
    }
}
